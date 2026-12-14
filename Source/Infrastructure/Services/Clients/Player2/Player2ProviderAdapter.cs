using RimMind.Application.Common.Helpers;
using RimMind.Application.Common.Interfaces.Abstractions;
using RimMind.Application.Common.Interfaces.Client;
using RimMind.Application.Common.Interfaces.Extension;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Presentation.Settings;

namespace RimMind.Infrastructure.Services.Clients.Player2
{
    /// <summary>
    /// Self-contained provider adapter wiring Player2 solely through Core's generic extension seams:
    /// <see cref="IAIClientFactory"/>, <see cref="IProviderSettingsDrawer"/>, and <see cref="IGameScopedService"/>.
    /// </summary>
    internal static class Player2ProviderAdapter
    {
        public static void Register(
            IExtensionRegistry<IAIClientFactory> clientFactories,
            IExtensionRegistry<IProviderSettingsDrawer>? settingsDrawers,
            IExtensionRegistry<IGameScopedService>? gameScopedServices,
            ISettingsProvider? settingsProvider,
            ILogSink? logSink)
        {
            var factory = new Player2ClientFactory(logSink);
            clientFactories.Register(factory);
            AIProviderRegistry.RegisterFromFactory(
                factory,
                displayLabelKey: "RimMind.Settings.Provider.Player2");

            var lifecycle = new Player2LifecycleService(settingsProvider);
            settingsDrawers?.Register(new Player2SettingsDrawer(lifecycle));
            gameScopedServices?.Register(Player2GameLifecycleService.Instance);
        }
    }
}
