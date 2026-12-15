using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RimMind.Application.Common.Interfaces.Context;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Application.Common.Models.Context;
using RimMind.Application.Features.Context;
using RimMind.Application.Features.Requests.Queue;
using RimMind.Domain.Enums;
using RimMind.Domain.ValueObjects;
using RimMind.Presentation.Settings;
using Xunit;

namespace RimMind.Tests.Contracts
{
    public sealed class ContextBoundariesAndSettingsContracts
    {
        [Fact]
        public async Task Scenario_scoped_priority_override_wins_for_target_scenario_and_cache_isolates_scopes()
        {
            var cache = new ProviderCache();
            var registry = new ContextKeyRegistryImpl(providerCache: cache);
            var builder = new ContextLayerBuilder();

            registry.Register(new ContextProviderDef(
                key: "system_prompt",
                layer: ContextLayer.L0_Static,
                priority: 0.5f,
                provider: (_, _) => Task.FromResult<string?>("core-global-fallback"),
                ownerMod: "RimMindCore",
                cacheScope: CacheScope.Static,
                stalenessTicks: 600));

            registry.Register(new ContextProviderDef(
                key: "system_prompt",
                layer: ContextLayer.L0_Static,
                priority: 1.0f,
                provider: (_, _) => Task.FromResult<string?>("advisor-scoped-prompt"),
                ownerMod: "TestAdvisorOwner",
                cacheScope: CacheScope.Static,
                stalenessTicks: 600,
                targetScenario: "advisor_decision"));

            registry.Register(new ContextProviderDef(
                key: "scoped_only_key",
                layer: ContextLayer.L0_Static,
                priority: 1.0f,
                provider: (_, _) => Task.FromResult<string?>("only-for-advisor"),
                ownerMod: "TestAdvisorOwner",
                cacheScope: CacheScope.Static,
                stalenessTicks: 600,
                targetScenario: "advisor_decision"));

            var keys = registry.GetAll().ToList();

            var advisorEntries = await builder.BuildLayerAsync(
                keys, pawn: null, new ProviderContext("advisor_decision", "trace-1"), cache, CancellationToken.None);
            Assert.Equal("advisor-scoped-prompt", advisorEntries.Single(e => e.SourceKey == "system_prompt").Content);
            Assert.Equal("only-for-advisor", advisorEntries.Single(e => e.SourceKey == "scoped_only_key").Content);

            // Different scenario must receive Core's global fallback (NOT cached advisor result)
            // and must NOT execute scoped_only_key.
            var genericEntries = await builder.BuildLayerAsync(
                keys, pawn: null, new ProviderContext("custom_scenario", "trace-2"), cache, CancellationToken.None);
            Assert.Equal("core-global-fallback", genericEntries.Single(e => e.SourceKey == "system_prompt").Content);
            Assert.DoesNotContain(genericEntries, e => e.SourceKey == "scoped_only_key");

            // Unregistering the scoped owner restores Core's global fallback for advisor_decision too.
            Assert.Equal(2, registry.UnregisterByOwner("TestAdvisorOwner"));
            var afterUnload = await builder.BuildLayerAsync(
                registry.GetAll().ToList(), pawn: null, new ProviderContext("advisor_decision", "trace-3"), cache, CancellationToken.None);
            Assert.Equal("core-global-fallback", afterUnload.Single(e => e.SourceKey == "system_prompt").Content);
        }

        [Fact]
        public void Lower_priority_global_registration_does_not_clobber_higher_priority_global_provider()
        {
            var registry = new ContextKeyRegistryImpl();

            registry.Register(new ContextProviderDef(
                key: "system_prompt",
                layer: ContextLayer.L0_Static,
                priority: 1.0f,
                provider: (_, _) => Task.FromResult<string?>("high-priority"),
                ownerMod: "HighOwner"));

            registry.Register(new ContextProviderDef(
                key: "system_prompt",
                layer: ContextLayer.L0_Static,
                priority: 0.5f,
                provider: (_, _) => Task.FromResult<string?>("low-priority"),
                ownerMod: "LowOwner"));

            var resolved = registry.ResolveProviderForScenario("system_prompt", "any");
            Assert.NotNull(resolved);
            Assert.Equal("HighOwner", resolved!.OwnerMod);
        }

        [Fact]
        public void ContextSettings_disabled_key_set_presets_and_defaults_have_zero_drift()
        {
            var settings = new ContextSettings();
            IContextIncludeSettings defaults = new DefaultContextSettings();

            // Every legacy key defaults to enabled in both ContextSettings and DefaultContextSettings.
            foreach (var (_, key) in ContextIncludeKeys.LegacyXmlMappings)
            {
                Assert.True(settings.IsKeyEnabled(key), $"Expected {key} enabled by default in ContextSettings.");
                Assert.True(defaults.IsKeyEnabled(key), $"Expected {key} enabled by default in DefaultContextSettings.");
            }
            Assert.Empty(settings.DisabledKeys);
            Assert.Empty(defaults.DisabledKeys);

            // Property setters round-trip cleanly into DisabledKeys (case-insensitive).
            settings.IncludeMoodThoughts = false;
            Assert.False(settings.IncludeMoodThoughts);
            Assert.False(settings.IsKeyEnabled("MOOD_THOUGHTS"));
            Assert.Contains(ContextIncludeKeys.MoodThoughts, settings.DisabledKeys);

            settings.SetKeyEnabled(ContextIncludeKeys.MoodThoughts, true);
            Assert.True(settings.IncludeMoodThoughts);
            Assert.Empty(settings.DisabledKeys);

            // Presets populate DisabledKeys cleanly and Full/Reset restore everything.
            settings.ApplyPreset(ContextPreset.Minimal);
            Assert.False(settings.IncludeAge);
            Assert.True(settings.IncludeRace);
            Assert.True(settings.IncludeThreats);
            Assert.Equal(ContextIncludeKeys.GetDisabledKeysForPreset(ContextPreset.Minimal).Count, settings.DisabledKeys.Count);

            settings.ApplyPreset(ContextPreset.Standard);
            Assert.False(settings.IncludeIdeology);
            Assert.False(settings.IncludeWealth);
            Assert.True(settings.IncludeSkills);

            settings.ApplyPreset(ContextPreset.Full);
            Assert.Empty(settings.DisabledKeys);
            Assert.Equal(1, settings.MinSkillLevel);

            settings.ResetToDefault();
            Assert.Empty(settings.DisabledKeys);
        }
    }
}
