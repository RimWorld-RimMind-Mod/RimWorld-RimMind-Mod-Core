using RimMind.Infrastructure.UI;
using RimMind.Infrastructure.UI.DebugActions;
using RimMind.Infrastructure.Verse;
using Verse;

namespace RimMind.DevHarness
{
    /// <summary>
    /// Optional dev-only bootstrapper that wires in-game QA, playthrough, and showcase runners
    /// into Core's overlay update loop when the optional RimMindDevHarness assembly is loaded.
    /// </summary>
    [StaticConstructorOnStartup]
    internal static class DevHarnessBootstrap
    {
        static DevHarnessBootstrap()
        {
            RimMindOverlayGameComponent.RegisterUpdateHook(BehaviorAutotestRunner.CheckStartup);
            RimMindOverlayGameComponent.RegisterUpdateHook(ShowcaseSceneCaptureRunner.CheckStartup);
        }
    }
}
