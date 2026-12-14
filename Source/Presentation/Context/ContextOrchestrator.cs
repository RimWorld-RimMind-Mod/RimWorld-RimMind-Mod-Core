using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RimMind.Application.Common.Interfaces.Abstractions;
using RimMind.Application.Common.Interfaces.Context;
using RimMind.Application.Common.Interfaces.Flywheel;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Application.Common.Interfaces.Npc;
using RimMind.Application.Common.Models;
using RimMind.Application.Common.Models.Client;
using RimMind.Application.Common.Models.Context;
using RimMind.Application.Common.Models.Prompt;
using RimMind.Application.Features.Context;
using RimMind.Application.Features.Flywheel;
using RimMind.Application.Features.Prompt;
using RimMind.Domain.Llm;
using RimMind.Domain.ValueObjects;
using Verse;

namespace RimMind.Presentation.Context
{
    public class ContextOrchestrator : IContextEngine
    {
        private const float DefaultContextBudget = RimMindDefaults.DefaultContextBudget;
        private const int DefaultTotalBudget = RimMindDefaults.DefaultTotalBudget;
        private const int DefaultReserveForOutput = RimMindDefaults.DefaultReserveForOutput;
        private const int DefaultBriefLimit = RimMindDefaults.DefaultBriefLimit;
        private const int CjkCharacterThreshold = 0x2E80;
        private const float TokenEstimateOther = RimMindDefaults.TokenEstimateMultiplier;
        private const float TokenEstimateCjk = RimMindDefaults.TokenEstimateDivider;
        private const float TokenEstimateOverhead = RimMindDefaults.TokenEstimateMinRatio;

        private readonly record struct BuildContext(
            string NpcId,
            string Scenario,
            float Budget,
            string? CurrentQuery,
            string[]? ExcludeKeys,
            int MaxTokens,
            float Temperature,
            object? Map,
            string? SpeakerName,
            int MaxRounds,
            bool IsMonologue
        );

        private int _globalResetGeneration;
        private readonly ConcurrentDictionary<string, int> _npcResetGenerations = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, byte> _npcPendingFullRebuild = new(StringComparer.Ordinal);
        private volatile bool _disposed;

        private readonly IHistoryManager _historyManager;
        private readonly INpcManagerAccessor _npcManagers;
        private readonly ContextBuildServices _buildServices;
        private readonly ISettingsProvider _settingsProvider;
        private readonly ITranslationService _translationService;
        private readonly IFlywheelParameterStore _flywheelParameterStore;
        private readonly ILogSink _logSink;
        private readonly EmbeddingSnapshotStore _embeddingSnapshotStore;
        private readonly IContextKeyRegistry _keyRegistry;
        private readonly IRelevanceTable _relevanceTable;
        private readonly ProviderCache? _providerCache;
        private readonly ITickProvider? _tickProvider;

        public ContextOrchestrator(
            IHistoryManager historyManager,
            INpcManagerAccessor npcManagers,
            ContextBuildServices buildServices,
            ISettingsProvider settingsProvider,
            ITranslationService translationService,
            IFlywheelParameterStore flywheelParameterStore,
            ILogSink logSink,
            EmbeddingSnapshotStore embeddingSnapshotStore,
            IContextKeyRegistry keyRegistry,
            IRelevanceTable relevanceTable,
            ProviderCache? providerCache = null,
            ITickProvider? tickProvider = null)
        {
            _historyManager = historyManager;
            _npcManagers = npcManagers ?? throw new ArgumentNullException(nameof(npcManagers));
            _buildServices = buildServices;
            _settingsProvider = settingsProvider;
            _translationService = translationService;
            _flywheelParameterStore = flywheelParameterStore;
            _logSink = logSink;
            _embeddingSnapshotStore = embeddingSnapshotStore;
            _keyRegistry = keyRegistry;
            _relevanceTable = relevanceTable;
            _providerCache = providerCache;
            _tickProvider = tickProvider;
        }

        public ContextOrchestrator(
            IHistoryManager historyManager,
            INpcManager? npcManager,
            ContextBuildServices buildServices,
            ISettingsProvider settingsProvider,
            ITranslationService translationService,
            IFlywheelParameterStore flywheelParameterStore,
            ILogSink logSink,
            EmbeddingSnapshotStore embeddingSnapshotStore,
            IContextKeyRegistry keyRegistry,
            IRelevanceTable relevanceTable,
            ProviderCache? providerCache = null,
            ITickProvider? tickProvider = null)
            : this(
                historyManager,
                new FixedNpcManagerAccessor(npcManager),
                buildServices,
                settingsProvider,
                translationService,
                flywheelParameterStore,
                logSink,
                embeddingSnapshotStore,
                keyRegistry,
                relevanceTable,
                providerCache,
                tickProvider)
        {
        }

        /// <summary>
        /// Builds a snapshot from envelope fields with parallel Provider execution.
        /// All layer builds run in parallel via Task.WhenAll. Each Provider is wrapped
        /// in try-catch so a single failure does not affect others.
        /// </summary>
        public Task<ContextSnapshot?> BuildSnapshotFromEnvelopeAsync(string npcId, string? currentQuery,
            int maxTokens = 800, float temperature = 0.7f, string? scenarioId = null,
            HashSet<string>? skipLayers = null,
            CancellationToken ct = default)
            => BuildSnapshotFromEnvelopeAsync(
                npcId,
                currentQuery,
                maxTokens,
                temperature,
                scenarioId,
                skipLayers,
                hints: null,
                ct: ct);

        public async Task<ContextSnapshot?> BuildSnapshotFromEnvelopeAsync(string npcId, string? currentQuery,
            int maxTokens, float temperature, string? scenarioId,
            HashSet<string>? skipLayers,
            IReadOnlyDictionary<string, string>? hints,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            if (_disposed) return null;

            string? speakerName = hints != null && hints.TryGetValue("SpeakerName", out var sn) && !string.IsNullOrEmpty(sn)
                ? sn
                : null;
            bool isMonologue = hints != null && hints.TryGetValue("IsMonologue", out var im) && bool.TryParse(im, out var parsedMonologue) && parsedMonologue;

            var ctx = new BuildContext(
                NpcId: npcId,
                Scenario: scenarioId ?? ScenarioIds.Dialogue,
                Budget: 0,
                CurrentQuery: currentQuery,
                ExcludeKeys: null,
                MaxTokens: maxTokens,
                Temperature: temperature,
                Map: null,
                SpeakerName: speakerName,
                MaxRounds: 0,
                IsMonologue: isMonologue
            );

            string scenario = ctx.Scenario;
            string l0CacheKey = $"{ctx.NpcId}_{scenario}";
            _buildServices.CacheManager.TouchCache(l0CacheKey);

            if (ConsumeFullRebuildFlag(ctx.NpcId))
            {
                _buildServices.DiffTracker.RemoveNpcKeyLastValues(ctx.NpcId);
                _buildServices.DiffTracker.ClearNpcDiffs(ctx.NpcId);
            }

            var snapshot = new ContextSnapshot
            {
                NpcId = ctx.NpcId,
                Scenario = scenario,
                MaxTokens = ctx.MaxTokens,
                Temperature = ctx.Temperature,
                CurrentQuery = ctx.CurrentQuery,
                BuildStartTicks = DateTime.Now.Ticks,
            };

            var npcManager = _npcManagers.Current;
            var pawn = npcManager?.FindPawnByNpcId(ctx.NpcId);
            if (pawn == null && ctx.Map != null)
                pawn = npcManager?.FindProxyPawnForMap((Verse.Map)ctx.Map!);

            var (schedule, filteredKeys, budget) = ScheduleBudget(ctx, scenario, pawn);
            PopulateSnapshotKeys(snapshot, schedule, filteredKeys);
            snapshot.BudgetValue = budget;

            IReadOnlyDictionary<string, object?>? providerHints = null;
            if (hints != null && hints.Count > 0)
            {
                var dict = new Dictionary<string, object?>(hints.Count, StringComparer.Ordinal);
                foreach (var kvp in hints)
                {
                    dict[kvp.Key] = kvp.Value;
                }
                providerHints = dict;
            }

            // Build ProviderContext for async provider calls
            var providerCtx = new ProviderContext(ctx.Scenario, Domain.ValueObjects.TraceContext.Current ?? "")
            {
                PawnId = (pawn as Verse.Pawn)?.thingIDNumber ?? 0,
                NpcId = ctx.NpcId,
                MapId = (pawn as Verse.Pawn)?.Map?.uniqueID,
                Hints = providerHints,
            };

            var layerBatchBuilder = new AsyncContextLayerBatchBuilder(
                _buildServices.LayerBuilder,
                _providerCache,
                _logSink);
            var layerResults = await layerBatchBuilder
                .BuildAsync(schedule, pawn, providerCtx, ctx.NpcId, scenario, skipLayers, ct)
                .ConfigureAwait(false);

            snapshot.AddEntries(layerResults.L0.Entries);
            snapshot.AddEntries(layerResults.L1.Entries);
            snapshot.AddEntries(layerResults.L2.Entries);
            if (skipLayers == null || !skipLayers.Contains("L3"))
                snapshot.AddEntries(layerResults.L3.Entries);
            if (skipLayers == null || !skipLayers.Contains("L4"))
                snapshot.AddEntries(layerResults.L4.Entries);
            snapshot.AddEntries(layerResults.L5.Entries);

            // Convert entries to ChatMessages
            var l0Msg = _buildServices.LayerBuilder.EntriesToLayerMessage(layerResults.L0.Entries, "L0");
            var l1Msg = _buildServices.LayerBuilder.EntriesToLayerMessage(layerResults.L1.Entries, "L1");
            var l2Msg = _buildServices.LayerBuilder.EntriesToLayerMessage(layerResults.L2.Entries, "L2");
            var l3Msg = _buildServices.LayerBuilder.EntriesToLayerMessage(layerResults.L3.Entries, "L3");
            var l4Msg = _buildServices.LayerBuilder.EntriesToLayerMessage(layerResults.L4.Entries, "L4");
            var l5Msg = _buildServices.LayerBuilder.EntriesToLayerMessage(layerResults.L5.Entries, "L5");

            snapshot.LatencyByLayerMs["L0"] = layerResults.L0.ElapsedMilliseconds;
            snapshot.LatencyByLayerMs["L1"] = layerResults.L1.ElapsedMilliseconds;
            snapshot.LatencyByLayerMs["L2"] = layerResults.L2.ElapsedMilliseconds;
            snapshot.LatencyByLayerMs["L3"] = layerResults.L3.ElapsedMilliseconds;
            snapshot.LatencyByLayerMs["L4"] = layerResults.L4.ElapsedMilliseconds;
            snapshot.LatencyByLayerMs["L5"] = layerResults.L5.ElapsedMilliseconds;

            // 4-Zone Cache-Optimized Context Order:
            // Zone 1: Immutable Static Prefix (L0)
            // Zone 2: Semi-Static Agent Profile (L1)
            // Zone 3: Append-Only Conversation History (L4 past turns)
            // Zone 4: Volatile Tail Suffix (L2 Environment, L3 State, L5 Sensor, and Current User Query)
            var messages = new List<ChatMessage>();
            if (l0Msg != null) { messages.Add(l0Msg); snapshot.Meta.L0Tokens = EstimateTokens(l0Msg.Content); }
            if (l1Msg != null) { messages.Add(l1Msg); snapshot.Meta.L1Tokens = EstimateTokens(l1Msg.Content); }

            // Zone 3: Append-Only History (Completed past turns and L4 history providers)
            if (l4Msg != null && (skipLayers == null || !skipLayers.Contains("L4")))
            {
                messages.Add(l4Msg);
                snapshot.Meta.L4Tokens += EstimateTokens(l4Msg.Content);
            }
            AppendConversationHistory(ctx, schedule, scenario, messages, snapshot);

            // Zone 4: Volatile Tail Suffix (Real-time dynamic observations)
            if (l2Msg != null) { messages.Add(l2Msg); snapshot.Meta.L2Tokens = EstimateTokens(l2Msg.Content); }
            if (l3Msg != null && (skipLayers == null || !skipLayers.Contains("L3"))) { messages.Add(l3Msg); snapshot.Meta.L3Tokens = EstimateTokens(l3Msg.Content); }
            if (l5Msg != null) { messages.Add(l5Msg); snapshot.Meta.L5Tokens = EstimateTokens(l5Msg.Content); }

            // Zone 4: Current User Query / Trigger
            AppendCurrentQuery(ctx, scenario, messages, snapshot);

            snapshot.SetMessages(messages);
            snapshot.Meta.TotalTokens = snapshot.Meta.L0Tokens + snapshot.Meta.L1Tokens +
                snapshot.Meta.L2Tokens + snapshot.Meta.L3Tokens + snapshot.Meta.L4Tokens + snapshot.Meta.L5Tokens;
            snapshot.EstimatedTokens = snapshot.Meta.TotalTokens;

            ApplyBudgetTrim(snapshot);

            snapshot.SetCommitPayload(filteredKeys, schedule, pawn);

            return snapshot;
        }

        private void AppendConversationHistory(BuildContext ctx, BudgetAllocation schedule, string scenario, List<ChatMessage> messages, ContextSnapshot snapshot)
        {
            int maxRounds = schedule.MaxHistoryRounds;
            var history = _historyManager.GetHistory(ctx.NpcId, maxRounds, scenario);
            foreach (var (role, content) in history)
            {
                messages.Add(new ChatMessage { Role = role, Content = content, LayerTag = "L4" });
                snapshot.Meta.L4Tokens += EstimateTokens(content);
            }
        }

        private void AppendCurrentQuery(BuildContext ctx, string scenario, List<ChatMessage> messages, ContextSnapshot snapshot)
        {
            bool currentQueryAdded = false;
            if (!string.IsNullOrEmpty(ctx.CurrentQuery))
            {
                var translationService = _translationService;
                string queryContent = !string.IsNullOrEmpty(ctx.SpeakerName)
                    ? translationService?.Translate("RimMind.Prompt.Dialogue.SpeakerSays", ctx.SpeakerName!, PromptSanitizer.SanitizeUserInput(ctx.CurrentQuery!))
                        ?? $"[{ctx.SpeakerName}]: {PromptSanitizer.SanitizeUserInput(ctx.CurrentQuery!)}"
                    : PromptSanitizer.SanitizeUserInput(ctx.CurrentQuery!);
                messages.Add(new ChatMessage { Role = "user", Content = queryContent, LayerTag = "L4" });
                snapshot.Meta.L4Tokens += EstimateTokens(queryContent);
                currentQueryAdded = true;
            }

            if (!currentQueryAdded)
            {
                string scenarioLabel = !string.IsNullOrEmpty(ctx.Scenario)
                    ? ctx.Scenario : "general";
                var translationService = _translationService;
                string autoAwaitContent = translationService?.Translate("RimMind.Prompt.AutoAwait", scenarioLabel)
                    ?? $"[AutoAwait: {scenarioLabel}]";
                messages.Add(new ChatMessage { Role = "user", Content = autoAwaitContent, LayerTag = "L4" });
                snapshot.Meta.L4Tokens += EstimateTokens(autoAwaitContent);
            }
        }

        private (BudgetAllocation schedule, List<KeyMeta> filteredKeys, float budget) ScheduleBudget(BuildContext ctx, string scenario, object? pawn)
        {
            var allKeys = _keyRegistry.GetAll();

            var scenarioMeta = ScenarioRegistry.Get(ctx.Scenario);

            var excludeSet = new HashSet<string>();
            if (scenarioMeta?.DefaultExcludeKeys != null)
                excludeSet.UnionWith(scenarioMeta.DefaultExcludeKeys);
            if (ctx.ExcludeKeys != null)
                excludeSet.UnionWith(ctx.ExcludeKeys);

            var filteredKeys = allKeys.Where(k => !excludeSet.Contains(k.Key)).ToList();

            float budget = ctx.Budget > 0
                ? ctx.Budget
                : (scenarioMeta?.DefaultBudget > 0
                    ? scenarioMeta.DefaultBudget
                    : (_settingsProvider?.Context?.ContextBudget > 0
                        ? _settingsProvider.Context.ContextBudget
                        : DefaultContextBudget));

            var sctx = new ScoringContext
            {
                Scenario = scenario,
                NpcId = ctx.NpcId,
                NowTicks = _tickProvider?.TicksGame ?? 0,
                Query = ctx.CurrentQuery,
                UserPinnedKeys = new HashSet<string>()
            };
            var schedule = _buildServices.BudgetScheduler.ScheduleWithContext(
                filteredKeys,
                sctx,
                ContextBudgetLimit.FromRatio(budget));

            return (schedule, filteredKeys, budget);
        }

        private void PopulateSnapshotKeys(ContextSnapshot snapshot, BudgetAllocation schedule, List<KeyMeta> filteredKeys)
        {
            var allScheduledKeys = schedule.L0Keys.Concat(schedule.L1Keys)
                .Concat(schedule.L2Keys).Concat(schedule.L3Keys).Concat(schedule.L4Keys).Concat(schedule.L5Keys)
                .Select(k => k.Key).ToArray();
            var scheduledKeySet = new HashSet<string>(allScheduledKeys);
            var trimmedKeyNames = filteredKeys.Where(k => !scheduledKeySet.Contains(k.Key))
                .Select(k => k.Key).ToArray();
            snapshot.IncludedKeys = allScheduledKeys;
            snapshot.TrimmedKeys = trimmedKeyNames;

            foreach (var key in schedule.L2Keys.Concat(schedule.L3Keys).Concat(schedule.L4Keys).Concat(schedule.L5Keys))
            {
                if (schedule.KeyScores.TryGetValue(key.Key, out var score) && score > 0)
                    snapshot.KeyScores[key.Key] = score;
                else if (key.CurrentScore > 0)
                    snapshot.KeyScores[key.Key] = key.CurrentScore;
            }

            if (_buildServices.DiffTracker.TryGetDiffStore(snapshot.NpcId, out var diffs))
                snapshot.DiffCount = diffs.Count;
        }

        private void ApplyBudgetTrim(ContextSnapshot snapshot)
        {
            if (snapshot.Messages == null || snapshot.Messages.Count == 0) return;

            int totalBudget = _flywheelParameterStore?.TotalBudget ?? DefaultTotalBudget;
            int reserveForOutput = _settingsProvider?.MaxTokens > 0
                ? Math.Min(_settingsProvider!.MaxTokens, DefaultReserveForOutput)
                : DefaultReserveForOutput;
            float budgetRatio = _settingsProvider?.Context?.ContextBudget ?? DefaultContextBudget;
            int allowedBudget = (int)(totalBudget * budgetRatio);
            int available = allowedBudget - reserveForOutput;
            if (available <= 0)
            {
                allowedBudget = totalBudget;
                available = totalBudget - reserveForOutput;
            }

            if (snapshot.EstimatedTokens <= available) return;

            var sections = new List<PromptSection>();
            var lastUserMsg = snapshot.Messages.LastOrDefault(m => m.Role == "user");
            foreach (var msg in snapshot.Messages)
            {
                int priority;
                if (msg.Role == "system" && msg.LayerTag == "L0")
                {
                    priority = PromptSection.PriorityCore; // 0: Immutable Static Prefix
                }
                else if (msg == lastUserMsg)
                {
                    priority = 2; // Current User Query - must be preserved
                }
                else if (msg.Role == "system" && msg.LayerTag == "L1")
                {
                    priority = 5; // Semi-static pawn profile - high priority
                }
                else if (msg.LayerTag == "L4")
                {
                    priority = 15; // History turns - droppable oldest-first if budget tight
                }
                else if (msg.Role == "system" && (msg.LayerTag == "L2" || msg.LayerTag == "L3" || msg.LayerTag == "L5"))
                {
                    priority = 25; // Volatile tail observations - can compress to brief or drop
                }
                else
                {
                    priority = PromptSection.PriorityAuxiliary; // 30
                }

                var section = new PromptSection(msg.Role ?? "unknown", msg.Content ?? "", priority)
                {
                    LayerTag = msg.LayerTag
                };

                if (msg.Role == "system" && (msg.LayerTag == "L2" || msg.LayerTag == "L3" || msg.LayerTag == "L5"))
                {
                    section.Compress = CompressToBrief;
                    section.IsCompressible = true;
                }

                sections.Add(section);
            }

            var budget = new PromptBudget(allowedBudget, reserveForOutput);
            var trimmed = budget.Compose(sections) ?? new List<PromptSection>();

            snapshot.ClearMessages();
            int l0 = 0, l1 = 0, l2 = 0, l3 = 0, l4 = 0, l5 = 0;
            foreach (var sec in trimmed)
            {
                snapshot.AddMessage(new ChatMessage
                {
                    Role = sec.Name,
                    Content = sec.Content,
                    LayerTag = sec.LayerTag
                });
                switch (sec.LayerTag)
                {
                    case "L0": l0 += sec.EstimatedTokens; break;
                    case "L1": l1 += sec.EstimatedTokens; break;
                    case "L2": l2 += sec.EstimatedTokens; break;
                    case "L3": l3 += sec.EstimatedTokens; break;
                    case "L4": l4 += sec.EstimatedTokens; break;
                    case "L5": l5 += sec.EstimatedTokens; break;
                }
            }
            snapshot.Meta.L0Tokens = l0;
            snapshot.Meta.L1Tokens = l1;
            snapshot.Meta.L2Tokens = l2;
            snapshot.Meta.L3Tokens = l3;
            snapshot.Meta.L4Tokens = l4;
            snapshot.Meta.L5Tokens = l5;
            snapshot.EstimatedTokens = trimmed.Sum(s => s.EstimatedTokens);
            snapshot.Meta.TotalTokens = snapshot.EstimatedTokens;

            if (_settingsProvider?.DebugLogging == true)
            {
                _logSink?.Message($"Budget trim applied for {snapshot.NpcId}: trimmed to {snapshot.EstimatedTokens} tokens (budget: {available})");
            }
        }

        private string CompressToBrief(string content)
        {
            if (string.IsNullOrEmpty(content)) return content;
            const int briefLimitFallback = DefaultBriefLimit;
            int briefLimit = _settingsProvider?.Context?.ContextBriefLimit ?? briefLimitFallback;
            if (content.Length <= briefLimit) return content;
            int cut = briefLimit;
            if (char.IsHighSurrogate(content[cut - 1])) cut--;
            return content.Substring(0, cut) + "...";
        }

        private static int EstimateTokens(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int cjk = 0, other = 0;
            foreach (char c in text)
            {
                if (c > CjkCharacterThreshold) cjk++;
                else other++;
            }
            return (int)(other / TokenEstimateOther + cjk / TokenEstimateCjk + TokenEstimateOverhead);
        }

        private bool ConsumeFullRebuildFlag(string npcId)
        {
            bool explicitRebuild = _npcPendingFullRebuild.TryRemove(npcId, out _);
            int currentGen = Volatile.Read(ref _globalResetGeneration);

            if (_npcResetGenerations.TryGetValue(npcId, out int seenGen))
            {
                if (seenGen != currentGen)
                {
                    _npcResetGenerations[npcId] = currentGen;
                    return true;
                }
                return explicitRebuild;
            }

            _npcResetGenerations.TryAdd(npcId, currentGen);
            return true;
        }

        public int GetL0CacheCount() => _buildServices.CacheManager.GetL0CacheCount();
        public int GetL1BlockCacheCount() => _buildServices.CacheManager.GetL1BlockCacheCount();
        public int GetDiffStoreCount() => _buildServices.DiffTracker.GetDiffStoreCount();
        public int GetEmbedCacheCount() => _buildServices.CacheManager.GetEmbedCacheCount();
        public void ResetCaches()
        {
            _buildServices.CacheManager.Reset();
            _buildServices.DiffTracker.Reset();
            _npcPendingFullRebuild.Clear();
            Interlocked.Increment(ref _globalResetGeneration);
        }
        public void TouchCache(string cacheKey) => _buildServices.CacheManager.TouchCache(cacheKey);
        public void RemoveL0CacheForNpc(string npcId) => _buildServices.CacheManager.RemoveL0CacheForNpc(npcId);
        public void InvalidateLayer(string npcId, ContextLayer layer) => _buildServices.CacheManager.InvalidateLayer(npcId, layer);
        public void InvalidateKey(string npcId, string key) => _buildServices.CacheManager.InvalidateKey(npcId, key);
        public void UpdateBaseline(string npcId) { _buildServices.CacheManager.UpdateBaseline(npcId); if (_buildServices.DiffTracker.TryGetDiffStore(npcId, out var diffs)) diffs.Clear(); }
        public void InvalidateNpc(string npcId)
        {
            _buildServices.CacheManager.InvalidateNpc(npcId);
            _providerCache?.InvalidateNpc(npcId);
            _buildServices.DiffTracker.ClearNpcDiffs(npcId);
            _buildServices.DiffTracker.RemoveNpcKeyLastValues(npcId);
            _historyManager.ClearHistory(npcId);
            _npcPendingFullRebuild[npcId] = 1;
        }
        public IBudgetScheduler? GetScheduler() => _buildServices.BudgetScheduler;
        public EmbeddingSnapshotStore? GetEmbeddingSnapshotStore() => _embeddingSnapshotStore;
        public void Dispose() { _disposed = true; }

        private sealed class FixedNpcManagerAccessor : INpcManagerAccessor
        {
            public FixedNpcManagerAccessor(INpcManager? current)
            {
                Current = current;
            }

            public INpcManager? Current { get; }
        }
    }
}
