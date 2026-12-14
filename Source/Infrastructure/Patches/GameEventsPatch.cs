using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimMind.Application.Features.GameEvents;
using RimMind.Presentation.Api;
using RimWorld;
using Verse;

namespace RimMind.Infrastructure.Patches
{
    /// <summary>
    /// Canonical RimMind-Core Harmony hooks for high-frequency RimWorld gameplay events.
    /// Publishes each event once onto <see cref="RimMindAPI.GameEvents"/> so downstream
    /// submodules subscribe instead of installing duplicate Harmony patches.
    /// </summary>
    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Learn))]
    internal static class SkillRecord_Learn_GameEventsPatch
    {
        [HarmonyPrefix]
        internal static void Prefix(SkillRecord __instance, float xp, out int __state)
        {
            __state = __instance != null && xp > 0f && !__instance.TotallyDisabled ? __instance.Level : -1;
        }

        [HarmonyPostfix]
        internal static void Postfix(SkillRecord __instance, float xp, int __state)
        {
            if (__instance == null || __state < 0 || __instance.Level <= __state) return;
            Pawn? pawn = __instance.Pawn;
            if (pawn == null) return;

            RimMindAPI.GameEvents.Publish(new SkillLevelUpGameEvent(
                PawnId: pawn.thingIDNumber,
                SkillDefName: __instance.def?.defName ?? string.Empty,
                OldLevel: __state,
                NewLevel: __instance.Level,
                SkillLabel: __instance.def?.label ?? __instance.def?.defName,
                PawnRef: pawn));
        }
    }

    [HarmonyPatch(
        typeof(Pawn_HealthTracker),
        nameof(Pawn_HealthTracker.AddHediff),
        new[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
    internal static class PawnHealthTracker_AddHediff_GameEventsPatch
    {
        private static readonly FieldInfo? PawnField = AccessTools.Field(typeof(Pawn_HealthTracker), "pawn");

        [HarmonyPostfix]
        internal static void Postfix(Pawn_HealthTracker __instance, Hediff hediff)
        {
            if (__instance == null || hediff?.def == null) return;
            if (PawnField?.GetValue(__instance) is not Pawn pawn) return;

            bool isLifeThreatening = hediff.CurStage?.lifeThreatening == true
                || (hediff.def.lethalSeverity > 0f && hediff.Severity >= hediff.def.lethalSeverity * 0.5f);
            string label = hediff.def.label ?? hediff.def.defName ?? string.Empty;
            string labelCap = !hediff.LabelCap.NullOrEmpty() ? hediff.LabelCap.ToString() : label;

            RimMindAPI.GameEvents.Publish(new HediffAddedGameEvent(
                PawnId: pawn.thingIDNumber,
                HediffDefName: hediff.def.defName ?? string.Empty,
                HediffLabel: label,
                Severity: hediff.Severity,
                IsBad: hediff.def.isBad,
                Tendable: hediff.def.tendable,
                MakesSickThought: hediff.def.makesSickThought,
                IsLifeThreatening: isLifeThreatening,
                PartLabel: hediff.Part?.Label,
                HediffLabelCap: labelCap,
                PawnRef: pawn,
                HediffRef: hediff));
        }
    }

    // Patch the public, non-virtual IncidentWorker.TryExecute entry point (never protected virtual TryExecuteWorker).
    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]
    internal static class IncidentWorker_TryExecute_GameEventsPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(IncidentWorker __instance, IncidentParms parms, bool __result)
        {
            if (!__result || __instance?.def == null) return;

            var def = __instance.def;
            int targetMapId = parms?.target is Map map ? map.uniqueID : -1;
            string label = !def.LabelCap.RawText.NullOrEmpty()
                ? def.LabelCap.RawText
                : (def.label ?? def.defName ?? string.Empty);

            RimMindAPI.GameEvents.Publish(new IncidentExecutedGameEvent(
                IncidentDefName: def.defName ?? string.Empty,
                CategoryDefName: def.category?.defName,
                TargetMapId: targetMapId,
                IncidentLabel: label,
                FactionName: parms?.faction?.Name,
                IsQuestIncident: parms?.quest != null,
                IncidentDefRef: def,
                IncidentParmsRef: parms,
                TargetRef: parms?.target));
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    internal static class Pawn_Kill_GameEventsPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(Pawn __instance, DamageInfo? dinfo)
        {
            if (__instance == null) return;

            string deadName = __instance.Name?.ToStringShort
                ?? __instance.def?.label
                ?? __instance.LabelShort
                ?? string.Empty;

            var relatedIds = CollectRelatedColonistIds(__instance);

            string? killerPawnId = null;
            string? killerLabel = null;
            Thing? instigator = dinfo.HasValue ? dinfo.Value.Instigator : null;
            if (instigator != null && !instigator.Destroyed)
            {
                if (instigator is Pawn killerPawn)
                {
                    killerPawnId = !string.IsNullOrEmpty(killerPawn.ThingID)
                        ? killerPawn.ThingID
                        : killerPawn.thingIDNumber.ToString();
                    killerLabel = killerPawn.Name?.ToStringShort ?? killerPawn.LabelShort;
                }
                else if (!instigator.Label.NullOrEmpty())
                {
                    killerLabel = instigator.Label;
                }
            }

            RimMindAPI.GameEvents.Publish(new PawnKilledGameEvent(
                DeadPawnId: __instance.thingIDNumber,
                DeadPawnName: deadName,
                WasColonist: __instance.IsColonist,
                RelatedColonistIds: relatedIds,
                KillerPawnId: killerPawnId,
                KillerLabel: killerLabel,
                DeadPawnRef: __instance,
                InstigatorRef: instigator));
        }

        private static IReadOnlyList<int> CollectRelatedColonistIds(Pawn dead)
        {
            var ids = new List<int>();
            var seen = new HashSet<int>();

            if (Find.Maps != null)
            {
                for (int m = 0; m < Find.Maps.Count; m++)
                {
                    var colonists = RimMindPawnLookup.GetFreeColonistsSafe(Find.Maps[m]);
                    for (int i = 0; i < colonists.Count; i++)
                    {
                        var pawn = colonists[i];
                        if (pawn == null || pawn == dead) continue;
                        if (pawn.relations?.DirectRelations?.Any(r => r.otherPawn == dead) == true
                            && seen.Add(pawn.thingIDNumber))
                        {
                            ids.Add(pawn.thingIDNumber);
                        }
                    }
                }
            }

            var caravans = Find.WorldObjects?.Caravans;
            if (caravans != null)
            {
                for (int c = 0; c < caravans.Count; c++)
                {
                    var caravan = caravans[c];
                    if (caravan == null || !caravan.IsPlayerControlled) continue;
                    var pawns = caravan.PawnsListForReading;
                    if (pawns == null) continue;
                    for (int i = 0; i < pawns.Count; i++)
                    {
                        var pawn = pawns[i];
                        if (pawn == null || pawn == dead || !pawn.IsFreeNonSlaveColonist || pawn.Dead || pawn.Destroyed || pawn.IsKidnapped())
                            continue;
                        if (pawn.relations?.DirectRelations?.Any(r => r.otherPawn == dead) == true
                            && seen.Add(pawn.thingIDNumber))
                        {
                            ids.Add(pawn.thingIDNumber);
                        }
                    }
                }
            }

            return ids;
        }
    }
}
