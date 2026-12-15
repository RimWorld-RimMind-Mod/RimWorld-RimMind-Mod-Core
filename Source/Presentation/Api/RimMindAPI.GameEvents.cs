using System;
using RimMind.Application.Features.GameEvents;
using RimMind.Infrastructure.Patches;
using Verse;

namespace RimMind.Presentation.Api
{
    public static partial class RimMindAPI
    {
        /// <summary>
        /// Shared game-event bus, humanlike ThingComp registration, and significance policy
        /// for RimMind submodules. Core owns the canonical RimWorld Harmony hooks and publishes
        /// events here once per occurrence.
        /// </summary>
        public static class GameEvents
        {
            public static GameEventHub Hub => GameEventHub.Shared;

            public static void Subscribe<TEvent>(string ownerModId, Action<TEvent> handler)
                => Hub.Subscribe(ownerModId, handler);

            public static int UnsubscribeByOwner(string ownerModId)
                => Hub.UnsubscribeByOwner(ownerModId);

            public static void Publish<TEvent>(TEvent evt)
                => Hub.Publish(evt);

            public static void Clear()
                => Hub.Clear();

            /// <summary>
            /// Registers a <see cref="CompProperties"/> subclass to be attached to every humanlike
            /// pawn <see cref="ThingDef"/> through Core's single <c>ThingDef.ResolveReferences</c> hook.
            /// </summary>
            public static void RegisterHumanlikeComp<TCompProperties>(string ownerModId)
                where TCompProperties : class, new()
                => AddAgentCompToHumanlikePatch.RegisterHumanlikeComp<TCompProperties>(ownerModId);

            public static int UnregisterHumanlikeCompsByOwner(string ownerModId)
                => AddAgentCompToHumanlikePatch.UnregisterHumanlikeCompsByOwner(ownerModId);

            public static bool IsSignificantInjury(
                bool isBad,
                bool tendable,
                bool makesSickThought,
                bool isLifeThreatening,
                float severity,
                float minSeverity = GameEventSignificancePolicy.DefaultMinInjurySeverity)
                => GameEventSignificancePolicy.IsSignificantInjury(
                    isBad,
                    tendable,
                    makesSickThought,
                    isLifeThreatening,
                    severity,
                    minSeverity);
        }
    }
}
