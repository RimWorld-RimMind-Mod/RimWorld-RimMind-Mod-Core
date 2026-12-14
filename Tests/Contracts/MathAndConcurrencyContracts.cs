using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RimMind.Application.Common.Models;
using RimMind.Application.Common.Models.Context;
using RimMind.Application.Common.Models.Flywheel;
using RimMind.Application.Common.Models.Pipeline;
using RimMind.Application.Features.Context;
using RimMind.Application.Features.Flywheel;
using RimMind.Application.Features.Pipeline.Unified;
using RimMind.Domain.Llm;
using RimMind.Domain.ValueObjects;
using RimMind.Testing;
using Xunit;

namespace RimMind.Tests.Contracts
{
    public sealed class MathAndConcurrencyContracts
    {
        [Fact]
        public void FlywheelRuleEngine_uses_DefaultTotalBudget_and_caps_ratio_recommendations()
        {
            ContractCaseRunner.Run(
                ("average prompt tokens below 90% of budget * DefaultTotalBudget do not falsely trigger increase", () =>
                {
                    var store = new FlywheelParameterStore();
                    store.UpdateParameter("ContextBudget", 0.6f); // 2400 tokens
                    var engine = new FlywheelRuleEngine(store);

                    // 1000 / 2400 = 0.417 -> well within [0.3, 0.9]; old 800-token bug gave 1000/480 = 2.08
                    var recs = engine.Evaluate(new Dictionary<string, float>
                    {
                        ["unified_tokens_used_avg"] = 1000f
                    });
                    Assert.Empty(recs);
                }),
                ("high utilization recommends increase capped at MaxContextBudgetRatio (1.0f)", () =>
                {
                    var store = new FlywheelParameterStore();
                    store.UpdateParameter("ContextBudget", 0.95f); // 3800 tokens
                    var engine = new FlywheelRuleEngine(store);

                    var recs = engine.Evaluate(new Dictionary<string, float>
                    {
                        ["unified_tokens_used_avg"] = 3700f // 3700 / 3800 = 0.974 > 0.9
                    });
                    var rec = Assert.Single(recs);
                    Assert.Equal("ContextBudget", rec.Target);
                    Assert.Equal(RimMindDefaults.MaxContextBudgetRatio, rec.RecommendedValue, 4);

                    // Already at cap 1.0f: must not emit a recommendation > 1.0f or a no-op
                    store.UpdateParameter("ContextBudget", 1.0f);
                    var atCap = engine.Evaluate(new Dictionary<string, float>
                    {
                        ["unified_tokens_used_avg"] = 3900f
                    });
                    Assert.Empty(atCap);
                }),
                ("low utilization recommends decrease floored at MinContextBudgetRatio (0.3f)", () =>
                {
                    var store = new FlywheelParameterStore();
                    store.UpdateParameter("ContextBudget", 0.6f); // 2400 tokens
                    var engine = new FlywheelRuleEngine(store);

                    var recs = engine.Evaluate(new Dictionary<string, float>
                    {
                        ["unified_tokens_used_avg"] = 500f // 500 / 2400 = 0.208 < 0.3
                    });
                    var rec = Assert.Single(recs);
                    Assert.Equal(0.54f, rec.RecommendedValue, 4);
                }));
        }

        [Fact]
        public void BudgetScheduler_separates_ratio_and_token_units_uses_true_halflife_and_preserves_essential_keys()
        {
            ContractCaseRunner.Run(
                ("FromRatio(>1.0f) scales DefaultTotalBudget and never collides with raw token budgets", () =>
                {
                    var scheduler = new BudgetScheduler();
                    var keys = new List<KeyMeta>
                    {
                        new("sys", ContextLayer.L0_Static, 1.0f, _ => new List<ContextEntry>(), "Core") { CurrentE = 50f },
                        new("opt1", ContextLayer.L3_State, 0.9f, _ => new List<ContextEntry>(), "Core") { CurrentE = 1500f },
                        new("opt2", ContextLayer.L3_State, 0.8f, _ => new List<ContextEntry>(), "Core") { CurrentE = 1500f }
                    };

                    var sctx = new ScoringContext { Scenario = "dialogue", NpcId = "pawn-1", NowTicks = 100 };
                    // Ratio 1.1f = 4400 tokens -> keeps all 3050 tokens (old bug read 1.1f as 1.1 tokens and dropped opt1 & opt2)
                    var ratioAlloc = scheduler.ScheduleWithContext(keys, sctx, ContextBudgetLimit.FromRatio(1.1f));
                    Assert.Single(ratioAlloc.L0Keys);
                    Assert.Equal(2, ratioAlloc.L3Keys.Count);

                    // Explicit token cap 1600 -> keeps L0 (50) + opt1 (1500), trims opt2
                    var tokenAlloc = scheduler.ScheduleWithContext(keys, sctx, ContextBudgetLimit.FromTokens(1600f));
                    Assert.Single(tokenAlloc.L0Keys);
                    Assert.Single(tokenAlloc.L3Keys);
                    Assert.Equal("opt1", tokenAlloc.L3Keys[0].Key);
                }),
                ("recency decays by exact half-life ln(2) and guards non-positive halflife", () =>
                {
                    var scheduler = new BudgetScheduler();
                    scheduler.SetConfig(new BudgetSchedulerConfig
                    {
                        W1 = 0f, W2 = 0f, W3 = 0f, W4 = 1.0f, W5 = 0f, W6 = 0f,
                        RecencyHalflife = 30000
                    });

                    var key = new KeyMeta("recency_probe", ContextLayer.L3_State, 0.5f, _ => new List<ContextEntry>(), "Core")
                    {
                        LastUpdatedTick = 1000
                    };

                    float scoreAtOneHalflife = scheduler.ScoreKey(key, new ScoringContext { NowTicks = 31000 });
                    float scoreAtTwoHalflives = scheduler.ScoreKey(key, new ScoringContext { NowTicks = 61000 });
                    Assert.Equal(0.5f, scoreAtOneHalflife, 3);
                    Assert.Equal(0.25f, scoreAtTwoHalflives, 3);

                    scheduler.SetConfig(new BudgetSchedulerConfig
                    {
                        W1 = 0f, W2 = 0f, W3 = 0f, W4 = 1.0f, W5 = 0f, W6 = 0f,
                        RecencyHalflife = 0
                    });
                    float scoreZeroHalflife = scheduler.ScoreKey(key, new ScoringContext { NowTicks = 2000 });
                    Assert.False(float.IsNaN(scoreZeroHalflife));
                    Assert.False(float.IsInfinity(scoreZeroHalflife));
                    Assert.Equal(0f, scoreZeroHalflife);
                }),
                ("L0_Static and user-pinned keys are preserved even when totalWeight <= 0", () =>
                {
                    var scheduler = new BudgetScheduler();
                    scheduler.SetConfig(new BudgetSchedulerConfig
                    {
                        W1 = 0f, W2 = 0f, W3 = 0f, W4 = 0f, W5 = 0f, W6 = 0f
                    });

                    var l0 = new KeyMeta("system_instruction", ContextLayer.L0_Static, 1.0f, _ => new List<ContextEntry>(), "Core") { CurrentE = 100f };
                    var opt = new KeyMeta("optional_zero", ContextLayer.L3_State, 0.5f, _ => new List<ContextEntry>(), "Core") { CurrentE = 100f };
                    var sctx = new ScoringContext { Scenario = "dialogue", NpcId = "pawn-1", NowTicks = 100 };

                    var alloc = scheduler.ScheduleWithContext(new List<KeyMeta> { l0, opt }, sctx, ContextBudgetLimit.FromRatio(0.6f));
                    Assert.Single(alloc.L0Keys);
                    Assert.Equal("system_instruction", alloc.L0Keys[0].Key);
                    Assert.Empty(alloc.L3Keys);
                }));
        }

        [Fact]
        public async Task ContextOrchestrator_isolates_per_npc_invalidation_under_concurrent_builds()
        {
            await ContractCaseRunner.RunAsync(
                ("InvalidateNpc(npcA) does not clear npcB diff state on subsequent build", async () =>
                {
                    var runtime = new AsyncContextBuildContracts.ContextRuntime();
                    runtime.Keys.Register(new ContextProviderDef(
                        "l0_sys",
                        ContextLayer.L0_Static,
                        1.0f,
                        (_, _) => Task.FromResult<string?>("sys"),
                        stalenessTicks: 0));

                    // Initial builds establish per-NPC generation tracking
                    await runtime.Engine.BuildSnapshotFromEnvelopeAsync("npcA", "hi", 200, 0.7f, "dialogue");
                    await runtime.Engine.BuildSnapshotFromEnvelopeAsync("npcB", "hi", 200, 0.7f, "dialogue");

                    // Seed a diff entry for npcB
                    runtime.Diffs.AddDiff("npcB", "mood", "Happy", "Sad", ContextLayer.L3_State);
                    Assert.True(runtime.Diffs.TryGetDiffStore("npcB", out var diffsBefore) && diffsBefore.Count > 0);

                    // Invalidating npcA must NOT touch npcB when npcB builds next
                    runtime.Engine.InvalidateNpc("npcA");
                    var snapB = await runtime.Engine.BuildSnapshotFromEnvelopeAsync("npcB", "next", 200, 0.7f, "dialogue");
                    Assert.NotNull(snapB);
                    Assert.True(snapB!.DiffCount > 0, "npcB diff state was wrongly wiped by InvalidateNpc(npcA)");
                }),
                ("concurrent multi-NPC builds and invalidations complete safely without cross-NPC bleed", async () =>
                {
                    var runtime = new AsyncContextBuildContracts.ContextRuntime();
                    runtime.Keys.Register(new ContextProviderDef(
                        "l0_sys",
                        ContextLayer.L0_Static,
                        1.0f,
                        (_, _) => Task.FromResult<string?>("sys"),
                        stalenessTicks: 0));

                    var npcIds = Enumerable.Range(0, 12).Select(i => $"npc-{i}").ToArray();
                    await Task.WhenAll(npcIds.Select(id =>
                        runtime.Engine.BuildSnapshotFromEnvelopeAsync(id, "init", 200, 0.7f, "dialogue")));

                    // Seed diffs on even NPCs, invalidate odd NPCs concurrently while building all NPCs
                    foreach (var id in npcIds.Where((_, idx) => idx % 2 == 0))
                    {
                        runtime.Diffs.AddDiff(id, "health", "100%", "80%", ContextLayer.L3_State);
                    }

                    var tasks = new List<Task>();
                    for (int i = 0; i < npcIds.Length; i++)
                    {
                        int idx = i;
                        string id = npcIds[idx];
                        if (idx % 2 == 1)
                        {
                            tasks.Add(Task.Run(() => runtime.Engine.InvalidateNpc(id)));
                        }
                        tasks.Add(Task.Run(async () =>
                        {
                            var snap = await runtime.Engine.BuildSnapshotFromEnvelopeAsync(id, "turn", 200, 0.7f, "dialogue");
                            Assert.NotNull(snap);
                            if (idx % 2 == 0)
                            {
                                Assert.True(snap!.DiffCount > 0, $"Even NPC {id} lost its diff state during concurrent odd-NPC invalidation");
                            }
                        }));
                    }

                    await Task.WhenAll(tasks);
                }));
        }

        [Fact]
        public async Task OutputGuardrailMiddleware_only_blocks_repetitive_action_when_current_tool_repeats_history()
        {
            await ContractCaseRunner.RunAsync(
                ("distinct 4th tool call is allowed after 3 identical past intents", async () =>
                {
                    var mw = new OutputGuardrailMiddleware();
                    var ctx = new LlmRequestContext(new LlmRequestEnvelope { RequestId = "r1", ModId = "Test" });
                    ctx.Items[PipelineContextKeys.RecentActionIntents] = new List<string> { "eat", "eat", "eat" };

                    await mw.InvokeAsync(ctx, c =>
                    {
                        c.Result = Result<LlmResponse, RimMindError>.Ok(new LlmResponse
                        {
                            ToolCallsJson = "[{\"id\":\"call_1\",\"type\":\"function\",\"function\":{\"name\":\"sleep\",\"arguments\":\"{}\"}}]"
                        });
                        return Task.CompletedTask;
                    });

                    Assert.False(ctx.IsShortCircuited);
                    Assert.True(ctx.Result?.IsOk == true);
                }),
                ("4th consecutive identical tool call is short-circuited", async () =>
                {
                    var mw = new OutputGuardrailMiddleware();
                    var ctx = new LlmRequestContext(new LlmRequestEnvelope { RequestId = "r2", ModId = "Test" });
                    ctx.Items[PipelineContextKeys.RecentActionIntents] = new List<string> { "eat", "eat", "eat" };

                    await mw.InvokeAsync(ctx, c =>
                    {
                        c.Result = Result<LlmResponse, RimMindError>.Ok(new LlmResponse
                        {
                            ToolCallsJson = "[{\"id\":\"call_2\",\"type\":\"function\",\"function\":{\"name\":\"eat\",\"arguments\":\"{}\"}}]"
                        });
                        return Task.CompletedTask;
                    });

                    Assert.True(ctx.IsShortCircuited);
                    Assert.True(ctx.Result?.IsErr == true);
                }));
        }
    }
}
