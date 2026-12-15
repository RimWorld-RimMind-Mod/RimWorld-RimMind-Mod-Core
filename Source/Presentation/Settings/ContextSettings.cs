using System;
using System.Collections.Generic;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Application.Common.Models;
using RimMind.Application.Common.Models.Context;
using RimMind.Domain.Enums;
using Verse;

namespace RimMind.Presentation.Settings
{
    /// <summary>
    /// Context assembly settings backed by a single <see cref="DisabledKeys"/> set rather than
    /// 28 separate boolean fields. Legacy <c>Include*</c> XML fields are migrated on load so
    /// existing user configs deserialize safely.
    /// </summary>
    public class ContextSettings : IExposable, IContextSettings
    {
        public HashSet<string> DisabledKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int MinSkillLevel = RimMindDefaults.DefaultMinSkillLevel;

        public float ContextBudget = RimMindDefaults.DefaultContextBudget;
        public int maxCacheEntries = RimMindDefaults.MaxCacheEntries;
        public int contextBriefLimit = RimMindDefaults.DefaultBriefLimit;
        public float moodDiffThreshold = RimMindDefaults.DefaultMoodDiffThreshold;
        public float temperatureDiffThreshold = RimMindDefaults.DefaultTemperatureDiffThreshold;
        public int environmentScanRadius = RimMindDefaults.DefaultEnvironmentScanRadius;
        public int environmentMaxItems = RimMindDefaults.DefaultEnvironmentMaxItems;
        public float threatThresholdHigh = RimMindDefaults.DefaultThreatThresholdHigh;
        public float threatThresholdMedium = RimMindDefaults.DefaultThreatThresholdMedium;
        public float threatThresholdLow = RimMindDefaults.DefaultThreatThresholdLow;

        IReadOnlyCollection<string> IContextIncludeSettings.DisabledKeys => DisabledKeys;

        public bool IsKeyEnabled(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return true;
            return DisabledKeys == null || !DisabledKeys.Contains(key);
        }

        public void SetKeyEnabled(string key, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            DisabledKeys ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (enabled) DisabledKeys.Remove(key);
            else DisabledKeys.Add(key);
        }

        public bool IncludeRace { get => IsKeyEnabled(ContextIncludeKeys.Race); set => SetKeyEnabled(ContextIncludeKeys.Race, value); }
        public bool IncludeAge { get => IsKeyEnabled(ContextIncludeKeys.Age); set => SetKeyEnabled(ContextIncludeKeys.Age, value); }
        public bool IncludeGender { get => IsKeyEnabled(ContextIncludeKeys.Gender); set => SetKeyEnabled(ContextIncludeKeys.Gender, value); }
        public bool IncludeBackstory { get => IsKeyEnabled(ContextIncludeKeys.Backstory); set => SetKeyEnabled(ContextIncludeKeys.Backstory, value); }
        public bool IncludeIdeology { get => IsKeyEnabled(ContextIncludeKeys.Ideology); set => SetKeyEnabled(ContextIncludeKeys.Ideology, value); }
        public bool IncludeTraits { get => IsKeyEnabled(ContextIncludeKeys.Traits); set => SetKeyEnabled(ContextIncludeKeys.Traits, value); }
        public bool IncludeSkills { get => IsKeyEnabled(ContextIncludeKeys.Skills); set => SetKeyEnabled(ContextIncludeKeys.Skills, value); }
        public bool IncludeHealth { get => IsKeyEnabled(ContextIncludeKeys.Health); set => SetKeyEnabled(ContextIncludeKeys.Health, value); }
        public bool IncludeCapacities { get => IsKeyEnabled(ContextIncludeKeys.Capacities); set => SetKeyEnabled(ContextIncludeKeys.Capacities, value); }
        public bool IncludeMood { get => IsKeyEnabled(ContextIncludeKeys.Mood); set => SetKeyEnabled(ContextIncludeKeys.Mood, value); }
        public bool IncludeMoodThoughts { get => IsKeyEnabled(ContextIncludeKeys.MoodThoughts); set => SetKeyEnabled(ContextIncludeKeys.MoodThoughts, value); }
        public bool IncludeCurrentJob { get => IsKeyEnabled(ContextIncludeKeys.CurrentJob); set => SetKeyEnabled(ContextIncludeKeys.CurrentJob, value); }
        public bool IncludeWorkPriorities { get => IsKeyEnabled(ContextIncludeKeys.WorkPriorities); set => SetKeyEnabled(ContextIncludeKeys.WorkPriorities, value); }
        public bool IncludeEquipment { get => IsKeyEnabled(ContextIncludeKeys.Equipment); set => SetKeyEnabled(ContextIncludeKeys.Equipment, value); }
        public bool IncludeInventory { get => IsKeyEnabled(ContextIncludeKeys.Inventory); set => SetKeyEnabled(ContextIncludeKeys.Inventory, value); }
        public bool IncludeLocation { get => IsKeyEnabled(ContextIncludeKeys.Location); set => SetKeyEnabled(ContextIncludeKeys.Location, value); }
        public bool IncludeRelations { get => IsKeyEnabled(ContextIncludeKeys.Relations); set => SetKeyEnabled(ContextIncludeKeys.Relations, value); }
        public bool IncludeGenes { get => IsKeyEnabled(ContextIncludeKeys.Genes); set => SetKeyEnabled(ContextIncludeKeys.Genes, value); }
        public bool IncludeSurroundings { get => IsKeyEnabled(ContextIncludeKeys.Surroundings); set => SetKeyEnabled(ContextIncludeKeys.Surroundings, value); }
        public bool IncludeCombatStatus { get => IsKeyEnabled(ContextIncludeKeys.CombatStatus); set => SetKeyEnabled(ContextIncludeKeys.CombatStatus, value); }
        public bool IncludeGameTime { get => IsKeyEnabled(ContextIncludeKeys.GameTime); set => SetKeyEnabled(ContextIncludeKeys.GameTime, value); }
        public bool IncludeColonistCount { get => IsKeyEnabled(ContextIncludeKeys.ColonistCount); set => SetKeyEnabled(ContextIncludeKeys.ColonistCount, value); }
        public bool IncludeColonistNames { get => IsKeyEnabled(ContextIncludeKeys.ColonistNames); set => SetKeyEnabled(ContextIncludeKeys.ColonistNames, value); }
        public bool IncludeWealth { get => IsKeyEnabled(ContextIncludeKeys.Wealth); set => SetKeyEnabled(ContextIncludeKeys.Wealth, value); }
        public bool IncludeFood { get => IsKeyEnabled(ContextIncludeKeys.Food); set => SetKeyEnabled(ContextIncludeKeys.Food, value); }
        public bool IncludeSeason { get => IsKeyEnabled(ContextIncludeKeys.Season); set => SetKeyEnabled(ContextIncludeKeys.Season, value); }
        public bool IncludeWeather { get => IsKeyEnabled(ContextIncludeKeys.Weather); set => SetKeyEnabled(ContextIncludeKeys.Weather, value); }
        public bool IncludeThreats { get => IsKeyEnabled(ContextIncludeKeys.Threats); set => SetKeyEnabled(ContextIncludeKeys.Threats, value); }

        int IPawnIncludeSettings.MinSkillLevel { get => MinSkillLevel; set => MinSkillLevel = value; }
        float IContextBudgetSettings.ContextBudget { get => ContextBudget; set => ContextBudget = value; }
        int IContextBudgetSettings.ContextBriefLimit => contextBriefLimit;
        int IContextBudgetSettings.MaxCacheEntries => maxCacheEntries;
        int IContextEnvironmentSettings.EnvironmentScanRadius => environmentScanRadius;
        int IContextEnvironmentSettings.EnvironmentMaxItems => environmentMaxItems;
        float IContextEnvironmentSettings.ThreatThresholdHigh => threatThresholdHigh;
        float IContextEnvironmentSettings.ThreatThresholdMedium => threatThresholdMedium;
        float IContextEnvironmentSettings.ThreatThresholdLow => threatThresholdLow;
        float IContextEnvironmentSettings.MoodDiffThreshold => moodDiffThreshold;
        float IContextEnvironmentSettings.TemperatureDiffThreshold => temperatureDiffThreshold;

        public void ExposeData()
        {
            List<string>? serializedDisabled = Scribe.mode == LoadSaveMode.Saving
                ? new List<string>(DisabledKeys)
                : null;
            Scribe_Collections.Look(ref serializedDisabled, "disabledContextKeys", LookMode.Value);

            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                DisabledKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (serializedDisabled != null)
                {
                    for (int i = 0; i < serializedDisabled.Count; i++)
                    {
                        if (!string.IsNullOrWhiteSpace(serializedDisabled[i]))
                            DisabledKeys.Add(serializedDisabled[i]);
                    }
                }
                else
                {
                    // Safe migration for pre-refactor configs that stored 28 individual Include* flags.
                    foreach (var (legacyField, key) in ContextIncludeKeys.LegacyXmlMappings)
                    {
                        bool included = true;
                        Scribe_Values.Look(ref included, legacyField, true);
                        if (!included)
                            DisabledKeys.Add(key);
                    }
                }
            }

            Scribe_Values.Look(ref MinSkillLevel, "MinSkillLevel", RimMindDefaults.DefaultMinSkillLevel);
            Scribe_Values.Look(ref ContextBudget, "ContextBudget", RimMindDefaults.DefaultContextBudget);
            Scribe_Values.Look(ref maxCacheEntries, "maxCacheEntries", RimMindDefaults.MaxCacheEntries);
            Scribe_Values.Look(ref contextBriefLimit, "contextBriefLimit", RimMindDefaults.DefaultBriefLimit);
            Scribe_Values.Look(ref moodDiffThreshold, "moodDiffThreshold", RimMindDefaults.DefaultMoodDiffThreshold);
            Scribe_Values.Look(ref temperatureDiffThreshold, "temperatureDiffThreshold", RimMindDefaults.DefaultTemperatureDiffThreshold);
            Scribe_Values.Look(ref environmentScanRadius, "environmentScanRadius", RimMindDefaults.DefaultEnvironmentScanRadius);
            Scribe_Values.Look(ref environmentMaxItems, "environmentMaxItems", RimMindDefaults.DefaultEnvironmentMaxItems);
            Scribe_Values.Look(ref threatThresholdHigh, "threatThresholdHigh", RimMindDefaults.DefaultThreatThresholdHigh);
            Scribe_Values.Look(ref threatThresholdMedium, "threatThresholdMedium", RimMindDefaults.DefaultThreatThresholdMedium);
            Scribe_Values.Look(ref threatThresholdLow, "threatThresholdLow", RimMindDefaults.DefaultThreatThresholdLow);
        }

        public void ApplyPreset(ContextPreset preset)
        {
            if (preset == ContextPreset.Custom)
                return;

            DisabledKeys = new HashSet<string>(
                ContextIncludeKeys.GetDisabledKeysForPreset(preset),
                StringComparer.OrdinalIgnoreCase);
            MinSkillLevel = ContextIncludeKeys.GetMinSkillLevelForPreset(preset);
            ContextBudget = ContextIncludeKeys.GetBudgetForPreset(preset);
        }

        public void ResetToDefault()
        {
            DisabledKeys = new HashSet<string>(
                ContextIncludeKeys.DefaultDisabledKeys,
                StringComparer.OrdinalIgnoreCase);
            MinSkillLevel = RimMindDefaults.DefaultMinSkillLevel;
            ContextBudget = RimMindDefaults.DefaultContextBudget;
        }
    }
}
