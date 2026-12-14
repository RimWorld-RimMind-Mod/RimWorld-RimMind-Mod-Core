using System;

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

        #region Transitional downstream IDs (removed once Stage 2 submodules self-declare OwnerModId)

        [Obsolete("Submodules own their own OwnerModId (e.g. RimMindSubmodBase.OwnerModId); migrate in Stage 2.")]
        public const string ActionsModId = "RimMindActions";

        [Obsolete("Submodules own their own OwnerModId (e.g. RimMindSubmodBase.OwnerModId); migrate in Stage 2.")]
        public const string AdvisorModId = "RimMindAdvisor";

        [Obsolete("Submodules own their own OwnerModId (e.g. RimMindSubmodBase.OwnerModId); migrate in Stage 2.")]
        public const string DialogueModId = "RimMindDialogue";

        [Obsolete("Submodules own their own OwnerModId (e.g. RimMindSubmodBase.OwnerModId); migrate in Stage 2.")]
        public const string MemoryModId = "RimMindMemory";

        [Obsolete("Submodules own their own OwnerModId (e.g. RimMindSubmodBase.OwnerModId); migrate in Stage 2.")]
        public const string PersonalityModId = "RimMindPersonality";

        [Obsolete("Submodules own their own OwnerModId (e.g. RimMindSubmodBase.OwnerModId); migrate in Stage 2.")]
        public const string StorytellerModId = "RimMindStoryteller";

        #endregion
    }
}
