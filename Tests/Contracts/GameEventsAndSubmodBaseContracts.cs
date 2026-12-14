using System;
using System.Collections.Generic;
using System.IO;
using RimMind.Application.Features.GameEvents;
using RimMind.Presentation.Settings;
using RimMind.Testing;
using UnityEngine;
using Xunit;

namespace RimMind.Tests.Contracts
{
    public sealed class GameEventsAndSubmodBaseContracts
    {
        private sealed class FakeSettingsTab : ISettingsTab
        {
            public FakeSettingsTab(string id, string ownerModId)
            {
                Id = id;
                OwnerModId = ownerModId;
            }

            public string Id { get; }
            public string OwnerModId { get; }
            public string Label => Id;
            public void Draw(Rect rect) { }
        }

        [Fact]
        public void GameEventHub_dispatches_all_five_canonical_event_types_and_isolates_subscriber_errors()
        {
            ContractCaseRunner.Run(
                ("all 5 GameEvents types deliver payloads with optional metadata and isolate throwing subscribers", () =>
                {
                    var errors = new List<string>();
                    var hub = new GameEventHub((owner, ex) => errors.Add($"{owner}:{ex.Message}"));

                    SkillLevelUpGameEvent? seenSkill = null;
                    HediffAddedGameEvent? seenHediff = null;
                    PawnKilledGameEvent? seenKill = null;
                    IncidentExecutedGameEvent? seenIncident = null;
                    FloatMenuOptionsGameEvent? seenFloatMenu = null;

                    hub.Subscribe<SkillLevelUpGameEvent>("BrokenMod", _ => throw new InvalidOperationException("boom"));
                    hub.Subscribe<SkillLevelUpGameEvent>("SubA", e => seenSkill = e);
                    hub.Subscribe<HediffAddedGameEvent>("SubA", e => seenHediff = e);
                    hub.Subscribe<PawnKilledGameEvent>("SubB", e => seenKill = e);
                    hub.Subscribe<IncidentExecutedGameEvent>("SubB", e => seenIncident = e);
                    hub.Subscribe<FloatMenuOptionsGameEvent>("SubC", e => seenFloatMenu = e);

                    hub.Publish(new SkillLevelUpGameEvent(1, "Shooting", 4, 5, SkillLabel: "Shooting", PawnRef: "pawn-obj"));
                    hub.Publish(new HediffAddedGameEvent(1, "Burn", "burn", 0.4f, true, true, false, false, "Left arm", HediffLabelCap: "Burn"));
                    hub.Publish(new PawnKilledGameEvent(2, "Bob", true, new[] { 1 }, KillerPawnId: "Pawn3", KillerLabel: "Raider"));
                    hub.Publish(new IncidentExecutedGameEvent("RaidEnemy", "ThreatBig", 7, IncidentLabel: "Raid", FactionName: "Pirates", IsQuestIncident: false));
                    hub.Publish(new FloatMenuOptionsGameEvent(1, 10f, 0f, 20f, SelectedPawnRef: "pawn-1", OptionsRef: "opts-list"));

                    Assert.Single(errors);
                    Assert.Equal("BrokenMod:boom", errors[0]);
                    Assert.Equal("Shooting", seenSkill?.SkillLabel);
                    Assert.Equal("pawn-obj", seenSkill?.PawnRef);
                    Assert.Equal("Burn", seenHediff?.HediffLabelCap);
                    Assert.Equal("Raider", seenKill?.KillerLabel);
                    Assert.Equal("Pirates", seenIncident?.FactionName);
                    Assert.Equal(20f, seenFloatMenu?.ClickZ);

                    Assert.Equal(2, hub.UnsubscribeByOwner("SubA"));
                    Assert.Equal(2, hub.UnsubscribeByOwner("SubB"));
                    Assert.Equal(1, hub.UnsubscribeByOwner("SubC"));
                    Assert.Equal(1, hub.UnsubscribeByOwner("BrokenMod"));
                    Assert.Equal(0, hub.SubscriberCount);
                }));
        }

        [Fact]
        public void SubmodSettingsTabMatcher_derives_canonical_OwnerModId_and_matches_all_submodule_tabs()
        {
            ContractCaseRunner.Run(
                ("DeriveOwnerModId and Matches resolve all 8 RimMind submodule naming patterns", () =>
                {
                    var cases = new[]
                    {
                        ("RimMindActionsMod", "RimMindActions", "Actions"),
                        ("RimMindAdvisorMod", "RimMindAdvisor", "Advisor"),
                        ("RimMindDialogueMod", "RimMindDialogue", "Dialogue"),
                        ("RimMindMemoryMod", "RimMindMemory", "Memory"),
                        ("RimMindPersonalityMod", "RimMindPersonality", "Personality"),
                        ("RimMindStorytellerMod", "RimMindStoryteller", "Storyteller"),
                        ("RimMindBridgeRimTalkMod", "RimMindBridgeRimTalk", "BridgeRimTalk"),
                        ("RimMindBridgeRimChatMod", "RimMindBridgeRimChat", "BridgeRimChat"),
                    };

                    foreach (var (typeName, expectedOwner, expectedShort) in cases)
                    {
                        string owner = SubmodSettingsTabMatcher.DeriveOwnerModId(typeName);
                        string shortName = SubmodSettingsTabMatcher.DeriveSubmoduleName(typeName);
                        Assert.Equal(expectedOwner, owner);
                        Assert.Equal(expectedShort, shortName);

                        var canonicalTab = new FakeSettingsTab("tab_" + expectedShort.ToLowerInvariant(), expectedOwner);
                        Assert.True(SubmodSettingsTabMatcher.Matches(canonicalTab, owner, shortName, typeName));

                        var unrelatedTab = new FakeSettingsTab("tab_other", "RimMindOther");
                        Assert.False(SubmodSettingsTabMatcher.Matches(unrelatedTab, owner, shortName, typeName));
                    }
                }));
        }

        [Fact]
        public void Core_owns_all_six_canonical_RimWorld_Harmony_event_hooks()
        {
            string coreSource = FindCoreSource();
            string gameEventsPatch = File.ReadAllText(Path.Combine(coreSource, "Infrastructure", "Patches", "GameEventsPatch.cs"));
            string compPatch = File.ReadAllText(Path.Combine(coreSource, "Infrastructure", "Patches", "AddAgentCompToHumanlikePatch.cs"));
            string floatMenuPatch = File.ReadAllText(Path.Combine(coreSource, "Infrastructure", "Patches", "FloatMenu_InnerVoice.cs"));

            Assert.Contains("[HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Learn))]", gameEventsPatch, StringComparison.Ordinal);
            Assert.Contains("typeof(Pawn_HealthTracker)", gameEventsPatch, StringComparison.Ordinal);
            Assert.Contains("nameof(Pawn_HealthTracker.AddHediff)", gameEventsPatch, StringComparison.Ordinal);
            Assert.Contains("[HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]", gameEventsPatch, StringComparison.Ordinal);
            Assert.Contains("[HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]", gameEventsPatch, StringComparison.Ordinal);
            Assert.Contains("[HarmonyPatch(typeof(ThingDef), nameof(ThingDef.ResolveReferences))]", compPatch, StringComparison.Ordinal);
            Assert.Contains("RegisterHumanlikeComp<TCompProperties>", compPatch, StringComparison.Ordinal);
            Assert.Contains("[HarmonyPatch(typeof(FloatMenuMakerMap), nameof(FloatMenuMakerMap.GetOptions))]", floatMenuPatch, StringComparison.Ordinal);
            Assert.Contains("FloatMenuOptionsGameEvent", floatMenuPatch, StringComparison.Ordinal);
        }

        private static string FindCoreSource()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "RimMind-Core", "Source")))
                dir = dir.Parent;
            return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("Repository root not found."), "RimMind-Core", "Source");
        }
    }
}
