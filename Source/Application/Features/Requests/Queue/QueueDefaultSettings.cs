using System;
using System.Collections.Generic;
using RimMind.Application.Common.Helpers;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Application.Common.Models;
using RimMind.Application.Common.Models.Client;
using RimMind.Application.Common.Models.Context;
using RimMind.Domain.Enums;

namespace RimMind.Application.Features.Requests.Queue
{
    internal sealed class DefaultSettingsProvider : ISettingsProvider
    {
        private static readonly IContextSettings SharedDefaultContext = new DefaultContextSettings();
        private const int kCircuitBreakerFailureThreshold = RimMindDefaults.CircuitBreakerFailureThreshold;
        private const int kCircuitBreakerOpenDurationSec = RimMindDefaults.CircuitBreakerOpenDurationSec;

        public int QueueProcessInterval { get => RimMindDefaults.QueueProcessInterval; set { } }
        public int MaxConcurrentRequests { get => RimMindDefaults.DefaultMaxConcurrentRequests; set { } }
        public int RequestTimeoutMs { get => RimMindDefaults.QueueRequestTimeoutMs; set { } }
        public int MaxRetryCount { get => RimMindDefaults.DefaultMaxRetryCount; set { } }
        public int RequestExpireTicks { get => RimMindDefaults.RequestExpireTicks; set { } }
        public int AgentTickInterval => RimMindDefaults.AgentTickInterval;
        public int BehaviorHistoryMax { get => RimMindDefaults.BehaviorHistoryMax; set { } }
        public int ThinkCooldownTicks => RimMindDefaults.ThinkCooldownTicks;
        public int MaxToolCallDepth => RimMindDefaults.DefaultMaxToolCallDepth;
        public int DefaultModCooldownTicks { get => RimMindDefaults.DefaultModCooldownTicks; set { } }
        public float ActivityFrequencyScale { get => RimMindDefaults.DefaultActivityFrequencyScale; set { } }
        public bool AutoActivateColonistAgents { get => false; set { } }
        public int MaxTokens { get => RimMindDefaults.MaxTokens; set { } }
        public float DefaultTemperature { get => RimMindDefaults.DefaultTemperature; set { } }
        public bool ForceJsonMode { get => true; set { } }
        public string ModelName { get => ""; set { } }
        public string Provider { get => AIProviderRegistry.GetDefaultProviderId(); set { } }
        public string ApiKey { get => ""; set { } }
        public string ApiEndpoint { get => ""; set { } }
        public IReadOnlyList<BackupEndpointNode>? BackupEndpoints => null;
        public bool DebugLogging { get => false; set { } }
        public int CircuitBreakerFailureThreshold => kCircuitBreakerFailureThreshold;
        public int CircuitBreakerOpenDurationSec => kCircuitBreakerOpenDurationSec;
        public int ContextCalibrateInterval { get => RimMindDefaults.FlywheelCalibrateInterval; set { } }
        public int ContextDiffLifetimeTicks { get => RimMindDefaults.ContextDiffLifetimeTicks; set { } }
        public bool IsConfigured => false;
        public IContextSettings Context => SharedDefaultContext;
        public bool RequestOverlayEnabled { get => true; set { } }
        public float RequestOverlayX { get => 20f; set { } }
        public float RequestOverlayY { get => 20f; set { } }
        public float RequestOverlayW { get => 300f; set { } }
        public float RequestOverlayH { get => 200f; set { } }
        public bool ShowAgentProgressFloat { get => false; set { } }
        public bool RequestOverlayAutoHideWhenEmpty { get => true; set { } }
        public bool EnableFloatingMentalMonitor { get => false; set { } }
        public string CustomPawnPrompt { get => ""; set { } }
        public string CustomMapPrompt { get => ""; set { } }
        public FlywheelAutoApplyMode AutoApplyMode { get => FlywheelAutoApplyMode.Off; set { } }
        public float AutoApplyConfidenceThreshold { get => RimMindDefaults.AutoApplyConfidenceThreshold; set { } }
        public string GetProviderOption(string key) => "";
        public void SetProviderOption(string key, string value) { }
        public void Persist() { /* Null Object: defaults are immutable, nothing to persist */ }

        AgentAutonomyLevel IAgentAutonomySettings.AutonomyLevel { get => AgentAutonomyLevel.Guided; set { } }
        bool IAgentAutonomySettings.ShouldApproveAction(RiskLevel risk) => risk <= RiskLevel.Medium;

        IReadOnlyCollection<string> IContextIncludeSettings.DisabledKeys => Context.DisabledKeys;
        bool IContextIncludeSettings.IsKeyEnabled(string key) => Context.IsKeyEnabled(key);
        void IContextIncludeSettings.SetKeyEnabled(string key, bool enabled) => Context.SetKeyEnabled(key, enabled);

        bool IPawnIncludeSettings.IncludeRace { get => Context.IncludeRace; set => Context.IncludeRace = value; }
        bool IPawnIncludeSettings.IncludeAge { get => Context.IncludeAge; set => Context.IncludeAge = value; }
        bool IPawnIncludeSettings.IncludeGender { get => Context.IncludeGender; set => Context.IncludeGender = value; }
        bool IPawnIncludeSettings.IncludeBackstory { get => Context.IncludeBackstory; set => Context.IncludeBackstory = value; }
        bool IPawnIncludeSettings.IncludeIdeology { get => Context.IncludeIdeology; set => Context.IncludeIdeology = value; }
        bool IPawnIncludeSettings.IncludeTraits { get => Context.IncludeTraits; set => Context.IncludeTraits = value; }
        bool IPawnIncludeSettings.IncludeSkills { get => Context.IncludeSkills; set => Context.IncludeSkills = value; }
        int IPawnIncludeSettings.MinSkillLevel { get => Context.MinSkillLevel; set => Context.MinSkillLevel = value; }
        bool IPawnIncludeSettings.IncludeHealth { get => Context.IncludeHealth; set => Context.IncludeHealth = value; }
        bool IPawnIncludeSettings.IncludeCapacities { get => Context.IncludeCapacities; set => Context.IncludeCapacities = value; }
        bool IPawnIncludeSettings.IncludeMood { get => Context.IncludeMood; set => Context.IncludeMood = value; }
        bool IPawnIncludeSettings.IncludeMoodThoughts { get => Context.IncludeMoodThoughts; set => Context.IncludeMoodThoughts = value; }
        bool IPawnIncludeSettings.IncludeCurrentJob { get => Context.IncludeCurrentJob; set => Context.IncludeCurrentJob = value; }
        bool IPawnIncludeSettings.IncludeWorkPriorities { get => Context.IncludeWorkPriorities; set => Context.IncludeWorkPriorities = value; }
        bool IPawnIncludeSettings.IncludeEquipment { get => Context.IncludeEquipment; set => Context.IncludeEquipment = value; }
        bool IPawnIncludeSettings.IncludeInventory { get => Context.IncludeInventory; set => Context.IncludeInventory = value; }
        bool IPawnIncludeSettings.IncludeLocation { get => Context.IncludeLocation; set => Context.IncludeLocation = value; }
        bool IPawnIncludeSettings.IncludeRelations { get => Context.IncludeRelations; set => Context.IncludeRelations = value; }
        bool IPawnIncludeSettings.IncludeGenes { get => Context.IncludeGenes; set => Context.IncludeGenes = value; }
        bool IPawnIncludeSettings.IncludeSurroundings { get => Context.IncludeSurroundings; set => Context.IncludeSurroundings = value; }
        bool IPawnIncludeSettings.IncludeCombatStatus { get => Context.IncludeCombatStatus; set => Context.IncludeCombatStatus = value; }
        bool IMapIncludeSettings.IncludeGameTime { get => Context.IncludeGameTime; set => Context.IncludeGameTime = value; }
        bool IMapIncludeSettings.IncludeSeason { get => Context.IncludeSeason; set => Context.IncludeSeason = value; }
        bool IMapIncludeSettings.IncludeWeather { get => Context.IncludeWeather; set => Context.IncludeWeather = value; }
        bool IColonyIncludeSettings.IncludeColonistCount { get => Context.IncludeColonistCount; set => Context.IncludeColonistCount = value; }
        bool IColonyIncludeSettings.IncludeColonistNames { get => Context.IncludeColonistNames; set => Context.IncludeColonistNames = value; }
        bool IColonyIncludeSettings.IncludeWealth { get => Context.IncludeWealth; set => Context.IncludeWealth = value; }
        bool IColonyIncludeSettings.IncludeFood { get => Context.IncludeFood; set => Context.IncludeFood = value; }
        bool IColonyIncludeSettings.IncludeThreats { get => Context.IncludeThreats; set => Context.IncludeThreats = value; }

        float IContextBudgetSettings.ContextBudget { get => Context.ContextBudget; set => Context.ContextBudget = value; }
        int IContextBudgetSettings.ContextBriefLimit => Context.ContextBriefLimit;
        int IContextBudgetSettings.MaxCacheEntries => Context.MaxCacheEntries;

        int IContextEnvironmentSettings.EnvironmentScanRadius => Context.EnvironmentScanRadius;
        int IContextEnvironmentSettings.EnvironmentMaxItems => Context.EnvironmentMaxItems;
        float IContextEnvironmentSettings.ThreatThresholdHigh => Context.ThreatThresholdHigh;
        float IContextEnvironmentSettings.ThreatThresholdMedium => Context.ThreatThresholdMedium;
        float IContextEnvironmentSettings.ThreatThresholdLow => Context.ThreatThresholdLow;
        float IContextEnvironmentSettings.MoodDiffThreshold => Context.MoodDiffThreshold;
        float IContextEnvironmentSettings.TemperatureDiffThreshold => Context.TemperatureDiffThreshold;

        void IContextSettings.ApplyPreset(ContextPreset preset) => Context.ApplyPreset(preset);
        void IContextSettings.ResetToDefault() => Context.ResetToDefault();
    }

    internal sealed class DefaultContextSettings : IContextSettings
    {
        private static readonly HashSet<string> SharedDisabledKeys = new HashSet<string>(
            ContextIncludeKeys.DefaultDisabledKeys,
            StringComparer.OrdinalIgnoreCase);

        public float ContextBudget { get => RimMindDefaults.DefaultContextBudget; set { } }
        public int ContextBriefLimit => RimMindDefaults.DefaultBriefLimit;
        public int EnvironmentScanRadius => RimMindDefaults.DefaultEnvironmentScanRadius;
        public int EnvironmentMaxItems => RimMindDefaults.DefaultEnvironmentMaxItems;
        public float ThreatThresholdHigh => RimMindDefaults.DefaultThreatThresholdHigh;
        public float ThreatThresholdMedium => RimMindDefaults.DefaultThreatThresholdMedium;
        public float ThreatThresholdLow => RimMindDefaults.DefaultThreatThresholdLow;
        public int MaxCacheEntries => RimMindDefaults.MaxCacheEntries;
        public float MoodDiffThreshold => RimMindDefaults.DefaultMoodDiffThreshold;
        public float TemperatureDiffThreshold => RimMindDefaults.DefaultTemperatureDiffThreshold;
        public int MinSkillLevel { get => RimMindDefaults.DefaultMinSkillLevel; set { } }

        public IReadOnlyCollection<string> DisabledKeys => SharedDisabledKeys;
        public bool IsKeyEnabled(string key) => string.IsNullOrWhiteSpace(key) || !SharedDisabledKeys.Contains(key);
        public void SetKeyEnabled(string key, bool enabled) { /* Immutable null-object default */ }

        public bool IncludeRace { get => IsKeyEnabled(ContextIncludeKeys.Race); set { } }
        public bool IncludeAge { get => IsKeyEnabled(ContextIncludeKeys.Age); set { } }
        public bool IncludeGender { get => IsKeyEnabled(ContextIncludeKeys.Gender); set { } }
        public bool IncludeBackstory { get => IsKeyEnabled(ContextIncludeKeys.Backstory); set { } }
        public bool IncludeIdeology { get => IsKeyEnabled(ContextIncludeKeys.Ideology); set { } }
        public bool IncludeTraits { get => IsKeyEnabled(ContextIncludeKeys.Traits); set { } }
        public bool IncludeSkills { get => IsKeyEnabled(ContextIncludeKeys.Skills); set { } }
        public bool IncludeHealth { get => IsKeyEnabled(ContextIncludeKeys.Health); set { } }
        public bool IncludeCapacities { get => IsKeyEnabled(ContextIncludeKeys.Capacities); set { } }
        public bool IncludeMood { get => IsKeyEnabled(ContextIncludeKeys.Mood); set { } }
        public bool IncludeMoodThoughts { get => IsKeyEnabled(ContextIncludeKeys.MoodThoughts); set { } }
        public bool IncludeCurrentJob { get => IsKeyEnabled(ContextIncludeKeys.CurrentJob); set { } }
        public bool IncludeWorkPriorities { get => IsKeyEnabled(ContextIncludeKeys.WorkPriorities); set { } }
        public bool IncludeEquipment { get => IsKeyEnabled(ContextIncludeKeys.Equipment); set { } }
        public bool IncludeInventory { get => IsKeyEnabled(ContextIncludeKeys.Inventory); set { } }
        public bool IncludeLocation { get => IsKeyEnabled(ContextIncludeKeys.Location); set { } }
        public bool IncludeRelations { get => IsKeyEnabled(ContextIncludeKeys.Relations); set { } }
        public bool IncludeGenes { get => IsKeyEnabled(ContextIncludeKeys.Genes); set { } }
        public bool IncludeSurroundings { get => IsKeyEnabled(ContextIncludeKeys.Surroundings); set { } }
        public bool IncludeCombatStatus { get => IsKeyEnabled(ContextIncludeKeys.CombatStatus); set { } }
        public bool IncludeGameTime { get => IsKeyEnabled(ContextIncludeKeys.GameTime); set { } }
        public bool IncludeColonistCount { get => IsKeyEnabled(ContextIncludeKeys.ColonistCount); set { } }
        public bool IncludeColonistNames { get => IsKeyEnabled(ContextIncludeKeys.ColonistNames); set { } }
        public bool IncludeWealth { get => IsKeyEnabled(ContextIncludeKeys.Wealth); set { } }
        public bool IncludeFood { get => IsKeyEnabled(ContextIncludeKeys.Food); set { } }
        public bool IncludeSeason { get => IsKeyEnabled(ContextIncludeKeys.Season); set { } }
        public bool IncludeWeather { get => IsKeyEnabled(ContextIncludeKeys.Weather); set { } }
        public bool IncludeThreats { get => IsKeyEnabled(ContextIncludeKeys.Threats); set { } }
        public void ApplyPreset(ContextPreset preset) { /* Immutable null-object default */ }
        public void ResetToDefault() { /* Immutable null-object default */ }
    }
}
