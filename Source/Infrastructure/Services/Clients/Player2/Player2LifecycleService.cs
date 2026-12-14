using RimMind.Application.Common.Constants;
using RimMind.Application.Common.Interfaces.Extension;
using RimMind.Application.Common.Interfaces.Internal;

namespace RimMind.Infrastructure.Services.Clients.Player2
{
    internal sealed class Player2LifecycleService
    {
        private readonly ISettingsProvider? _settingsProvider;

        public Player2LifecycleService(ISettingsProvider? settingsProvider = null)
        {
            _settingsProvider = settingsProvider;
        }

        public void StopHealthCheck()
        {
            Player2Client.StopHealthCheck();
        }

        public void CheckStatusAndNotify()
        {
            Player2Client.CheckPlayer2StatusAndNotify();
        }

        public void RefreshBalance()
        {
            Player2Client.RefreshJoulesBalance(_settingsProvider);
        }

        public float CachedBalance => Player2Client.CachedJoulesBalance;
        public bool IsAvailable => Player2Client.CachedJoulesBalance >= 0;
    }

    internal sealed class Player2GameLifecycleService : IGameScopedService
    {
        public static readonly Player2GameLifecycleService Instance = new Player2GameLifecycleService();

        public string Id => "core.player2.game_lifecycle";
        public string OwnerModId => RimMindOwnerConsts.CoreModId;

        public void OnGameStarted()
        {
        }

        public void OnGameStopped()
        {
            Player2Client.StopHealthCheck();
        }
    }
}
