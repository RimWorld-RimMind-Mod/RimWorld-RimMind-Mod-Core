using System;
using RimMind.Application.Common.Interfaces;
using RimMind.Application.Common.Interfaces.Context;
using RimMind.Application.Common.Interfaces.Extension;
using RimMind.Application.Common.Interfaces.Flywheel;

namespace RimMind.Presentation.Runtime
{
    /// <summary>
    /// Lifecycle Manager: responsible for Initialize, Shutdown, and Reset operations.
    /// Extracted from RimMindRuntime to satisfy SRP.
    /// </summary>
    internal sealed class RimMindLifecycleManager
    {
        private readonly ITelemetryCollector _telemetry;
        private readonly IContextEngine _contextEngine;
        private readonly IExtensionRegistry<IGameScopedService>? _gameScopedServices;
        private readonly IAgentBus _agentBus;
        private readonly IContextKeyRegistry? _keyRegistry;
        private volatile bool _isShutdown;

        public bool IsShutdown => _isShutdown;

        public RimMindLifecycleManager(
            ITelemetryCollector telemetry,
            IContextEngine contextEngine,
            IExtensionRegistry<IGameScopedService>? gameScopedServices,
            IAgentBus agentBus,
            IContextKeyRegistry? keyRegistry = null)
        {
            _telemetry = telemetry;
            _contextEngine = contextEngine;
            _gameScopedServices = gameScopedServices;
            _agentBus = agentBus;
            _keyRegistry = keyRegistry;
        }

        public void Shutdown()
        {
            if (_isShutdown) return;
            _isShutdown = true;
            (_telemetry as IDisposable)?.Dispose();
            _contextEngine.Dispose();
            _keyRegistry?.Clear();
            _agentBus.ClearAllSubscribers();
            if (_gameScopedServices != null)
            {
                RimMindRuntimeGameComponent.NotifyGameStopped(_gameScopedServices);
            }
        }
    }
}
