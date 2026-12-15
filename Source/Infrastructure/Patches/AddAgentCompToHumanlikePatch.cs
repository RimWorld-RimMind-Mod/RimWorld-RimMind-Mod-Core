using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimMind.Infrastructure.Verse;
using RimWorld;
using Verse;

namespace RimMind.Infrastructure.Patches
{
    [HarmonyPatch(typeof(ThingDef), nameof(ThingDef.ResolveReferences))]
    public static class AddAgentCompToHumanlikePatch
    {
        private sealed class RegisteredCompEntry
        {
            public RegisteredCompEntry(string ownerModId, Type compPropertiesType, Func<CompProperties> factory)
            {
                OwnerModId = ownerModId;
                CompPropertiesType = compPropertiesType;
                Factory = factory;
            }

            public string OwnerModId { get; }
            public Type CompPropertiesType { get; }
            public Func<CompProperties> Factory { get; }
        }

        private static readonly object RegistrySync = new object();
        private static readonly List<RegisteredCompEntry> RegisteredComps = new List<RegisteredCompEntry>();

        /// <summary>
        /// Registers a <see cref="CompProperties"/> subclass to be injected into every humanlike Pawn
        /// <see cref="ThingDef"/> via Core's single canonical <c>ThingDef.ResolveReferences</c> patch.
        /// Also retroactively applies to already-resolved humanlike defs if invoked after def loading.
        /// </summary>
        public static void RegisterHumanlikeComp<TCompProperties>(string ownerModId)
            where TCompProperties : class, new()
        {
            if (string.IsNullOrWhiteSpace(ownerModId))
                throw new ArgumentException("Owner mod ID cannot be null or whitespace.", nameof(ownerModId));
            if (!typeof(CompProperties).IsAssignableFrom(typeof(TCompProperties)))
                throw new ArgumentException($"{typeof(TCompProperties).FullName} must inherit from Verse.CompProperties.", nameof(TCompProperties));

            var entry = new RegisteredCompEntry(
                ownerModId,
                typeof(TCompProperties),
                () => (CompProperties)(object)new TCompProperties());
            lock (RegistrySync)
            {
                bool alreadyRegistered = RegisteredComps.Any(e =>
                    e.CompPropertiesType == entry.CompPropertiesType &&
                    string.Equals(e.OwnerModId, entry.OwnerModId, StringComparison.Ordinal));
                if (!alreadyRegistered)
                {
                    RegisteredComps.Add(entry);
                }
            }

            TryApplyRetroactively(entry);
        }

        public static int UnregisterHumanlikeCompsByOwner(string ownerModId)
        {
            if (string.IsNullOrWhiteSpace(ownerModId))
                return 0;

            lock (RegistrySync)
            {
                return RegisteredComps.RemoveAll(e =>
                    string.Equals(e.OwnerModId, ownerModId, StringComparison.Ordinal));
            }
        }

        [HarmonyPostfix]
        public static void Postfix(ThingDef __instance)
        {
            if (!IsHumanlikePawnDef(__instance)) return;

            __instance.comps ??= new List<CompProperties>();
            if (!__instance.comps.Any(c => c is CompProperties_PawnAgent))
                __instance.comps.Add(new CompProperties_PawnAgent());

            __instance.inspectorTabs ??= new List<Type>();
            if (!__instance.inspectorTabs.Contains(typeof(ITab_Pawn_Agent)))
                __instance.inspectorTabs.Add(typeof(ITab_Pawn_Agent));

            RegisteredCompEntry[] extras;
            lock (RegistrySync)
            {
                if (RegisteredComps.Count == 0) return;
                extras = RegisteredComps.ToArray();
            }

            for (int i = 0; i < extras.Length; i++)
            {
                EnsureCompPresent(__instance, extras[i]);
            }
        }

        private static bool IsHumanlikePawnDef(ThingDef? def)
        {
            if (def == null || def.IsCorpse) return false;
            if (def.thingClass == null || !typeof(Pawn).IsAssignableFrom(def.thingClass)) return false;
            return def.race?.intelligence == Intelligence.Humanlike;
        }

        private static void EnsureCompPresent(ThingDef def, RegisteredCompEntry entry)
        {
            def.comps ??= new List<CompProperties>();
            if (def.comps.Any(c => c != null && c.GetType() == entry.CompPropertiesType))
                return;
            def.comps.Add(entry.Factory());
        }

        private static void TryApplyRetroactively(RegisteredCompEntry entry)
        {
            try
            {
                var allDefs = DefDatabase<ThingDef>.AllDefsListForReading;
                if (allDefs == null || allDefs.Count == 0) return;
                for (int i = 0; i < allDefs.Count; i++)
                {
                    var def = allDefs[i];
                    if (IsHumanlikePawnDef(def))
                    {
                        EnsureCompPresent(def, entry);
                    }
                }
            }
            catch
            {
                // DefDatabase may not be initialized during early Mod construction or unit tests;
                // Postfix on ThingDef.ResolveReferences will handle injection when defs load.
            }
        }
    }
}
