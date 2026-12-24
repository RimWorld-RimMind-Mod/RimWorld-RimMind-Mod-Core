namespace RimMind.Application.Common.Constants
{
    /// <summary>
    /// Core-owned OwnerModId constants. Downstream submodules own their own OwnerModId
    /// (for example via <c>RimMindSubmodBase.OwnerModId</c>) rather than coupling Core
    /// to downstream module names.
    /// </summary>
    public static class RimMindOwnerConsts
    {
        /// <summary>Core module OwnerModId.</summary>
        public const string CoreModId = "RimMindCore";

        /// <summary>Core Agent request source ModId.</summary>
        public const string AgentModId = "RimMind.Agent";
    }
}
