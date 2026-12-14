using System;

namespace RimMind.Presentation.Settings
{
    /// <summary>
    /// Pure helper for deriving canonical OwnerModId / SubmoduleName and matching
    /// registered <see cref="ISettingsTab"/> instances in <see cref="RimMind.Presentation.RimMindSubmodBase{TSettings}"/>.
    /// </summary>
    internal static class SubmodSettingsTabMatcher
    {
        public static string DeriveOwnerModId(string modTypeName)
        {
            if (string.IsNullOrWhiteSpace(modTypeName))
                return string.Empty;

            return modTypeName.EndsWith("Mod", StringComparison.Ordinal) && modTypeName.Length > 3
                ? modTypeName.Substring(0, modTypeName.Length - 3)
                : modTypeName;
        }

        public static string DeriveSubmoduleName(string modTypeName)
        {
            string owner = DeriveOwnerModId(modTypeName);
            return owner.StartsWith("RimMind", StringComparison.Ordinal) && owner.Length > 7
                ? owner.Substring(7)
                : owner;
        }

        public static bool Matches(
            ISettingsTab? tab,
            string ownerModId,
            string submoduleName,
            string modTypeName)
        {
            if (tab == null) return false;
            return string.Equals(tab.OwnerModId, ownerModId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(tab.OwnerModId, submoduleName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(tab.Id, ownerModId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(tab.Id, submoduleName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(tab.OwnerModId, modTypeName, StringComparison.OrdinalIgnoreCase);
        }
    }
}
