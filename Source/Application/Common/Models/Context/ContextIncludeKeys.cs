using System;
using System.Collections.Generic;
using RimMind.Domain.Enums;

namespace RimMind.Application.Common.Models.Context
{
    /// <summary>
    /// Single source of truth for context-include toggle keys, presets, and legacy Scribe field names.
    /// Replaces 28 duplicated boolean fields across ContextSettings and DefaultContextSettings.
    /// </summary>
    public static class ContextIncludeKeys
    {
        public const string Race = "race";
        public const string Age = "age";
        public const string Gender = "gender";
        public const string Backstory = "backstory";
        public const string Ideology = "ideology";
        public const string Traits = "traits";
        public const string Skills = "skills";
        public const string Health = "health";
        public const string Capacities = "capacities";
        public const string Mood = "mood";
        public const string MoodThoughts = "mood_thoughts";
        public const string CurrentJob = "current_job";
        public const string WorkPriorities = "work_priorities";
        public const string Equipment = "equipment";
        public const string Inventory = "inventory";
        public const string Location = "location";
        public const string Relations = "relations";
        public const string Genes = "genes";
        public const string Surroundings = "surroundings";
        public const string CombatStatus = "combat_status";
        public const string GameTime = "game_time";
        public const string ColonistCount = "colonist_count";
        public const string ColonistNames = "colonist_names";
        public const string Wealth = "wealth";
        public const string Food = "food";
        public const string Season = "season";
        public const string Weather = "weather";
        public const string Threats = "threats";

        public static readonly (string LegacyFieldName, string Key)[] LegacyXmlMappings =
        {
            ("IncludeRace", Race),
            ("IncludeAge", Age),
            ("IncludeGender", Gender),
            ("IncludeBackstory", Backstory),
            ("IncludeIdeology", Ideology),
            ("IncludeTraits", Traits),
            ("IncludeSkills", Skills),
            ("IncludeHealth", Health),
            ("IncludeCapacities", Capacities),
            ("IncludeMood", Mood),
            ("IncludeMoodThoughts", MoodThoughts),
            ("IncludeCurrentJob", CurrentJob),
            ("IncludeWorkPriorities", WorkPriorities),
            ("IncludeEquipment", Equipment),
            ("IncludeInventory", Inventory),
            ("IncludeLocation", Location),
            ("IncludeRelations", Relations),
            ("IncludeGenes", Genes),
            ("IncludeSurroundings", Surroundings),
            ("IncludeCombatStatus", CombatStatus),
            ("IncludeGameTime", GameTime),
            ("IncludeColonistCount", ColonistCount),
            ("IncludeColonistNames", ColonistNames),
            ("IncludeWealth", Wealth),
            ("IncludeFood", Food),
            ("IncludeSeason", Season),
            ("IncludeWeather", Weather),
            ("IncludeThreats", Threats),
        };

        private static readonly string[] MinimalDisabledKeys =
        {
            Age, Gender, Backstory, Ideology, Traits, Skills, Capacities, MoodThoughts,
            CurrentJob, WorkPriorities, Equipment, Inventory, Location, Relations, Genes,
            Surroundings, GameTime, ColonistNames, Wealth, Food, Season
        };

        private static readonly string[] StandardDisabledKeys =
        {
            Ideology, MoodThoughts, Inventory, Location, Surroundings, Wealth
        };

        public static IReadOnlyList<string> DefaultDisabledKeys => Array.Empty<string>();

        public static IReadOnlyList<string> GetDisabledKeysForPreset(ContextPreset preset)
        {
            return preset switch
            {
                ContextPreset.Minimal => MinimalDisabledKeys,
                ContextPreset.Standard => StandardDisabledKeys,
                ContextPreset.Full => Array.Empty<string>(),
                _ => Array.Empty<string>()
            };
        }

        public static float GetBudgetForPreset(ContextPreset preset)
        {
            return preset switch
            {
                ContextPreset.Minimal => RimMindDefaults.MinContextBudgetRatio,
                ContextPreset.Standard => RimMindDefaults.DefaultContextBudget,
                ContextPreset.Full => RimMindDefaults.MaxContextBudgetRatio,
                _ => RimMindDefaults.DefaultContextBudget
            };
        }

        public static int GetMinSkillLevelForPreset(ContextPreset preset)
        {
            return preset == ContextPreset.Full ? 1 : RimMindDefaults.DefaultMinSkillLevel;
        }
    }
}
