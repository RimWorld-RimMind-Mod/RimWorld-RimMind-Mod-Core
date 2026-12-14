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

        #region Transitional downstream IDs (deprecated: submodules should self-declare OwnerModId)

        [Obsolete("Submodules should declare their own OwnerModId (or inherit RimMindSubmodBase.OwnerModId).")]
        public const string ActionsModId = "RimMindActions";

        [Obsolete("Submodules should declare their own OwnerModId (or inherit RimMindSubmodBase.OwnerModId).")]
        public const string AdvisorModId = "RimMindAdvisor";

        [Obsolete("Submodules should declare their own OwnerModId (or inherit RimMindSubmodBase.OwnerModId).")]
        public const string DialogueModId = "RimMindDialogue";

        [Obsolete("Submodules should declare their own OwnerModId (or inherit RimMindSubmodBase.OwnerModId).")]
        public const string MemoryModId = "RimMindMemory";

        [Obsolete("Submodules should declare their own OwnerModId (or inherit RimMindSubmodBase.OwnerModId).")]
        public const string PersonalityModId = "RimMindPersonality";

        [Obsolete("Submodules should declare their own OwnerModId (or inherit RimMindSubmodBase.OwnerModId).")]
        public const string StorytellerModId = "RimMindStoryteller";

        #endregion
    }
}
