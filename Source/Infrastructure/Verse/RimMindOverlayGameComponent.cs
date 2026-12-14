using System;
using System.Collections.Generic;
using RimMind.Infrastructure.UI;
using UnityEngine;
using Verse;

namespace RimMind.Infrastructure.Verse
{
    public class RimMindOverlayGameComponent : GameComponent
    {
        private static readonly object HookSync = new object();
        private static readonly List<Action> UpdateHooks = new List<Action>();

        public RimMindOverlayGameComponent(Game game) : base() { }

        internal static void RegisterUpdateHook(Action hook)
        {
            if (hook == null) return;
            lock (HookSync)
            {
                if (!UpdateHooks.Contains(hook))
                    UpdateHooks.Add(hook);
            }
        }

        public override void GameComponentUpdate()
        {
            RimMind.Infrastructure.Services.Verse.VerseLogSink.FlushPendingOnMainThread();
            RimMind.Infrastructure.UI.Layout.UiCaptureRunner.CheckStartup();

            Action[] hooks;
            lock (HookSync)
            {
                if (UpdateHooks.Count == 0) return;
                hooks = UpdateHooks.ToArray();
            }

            for (int i = 0; i < hooks.Length; i++)
            {
                hooks[i]();
            }
        }

        public override void GameComponentOnGUI()
        {
            if (Current.ProgramState != ProgramState.Playing) return;

            RequestOverlay.OnGUI();
        }
    }
}
