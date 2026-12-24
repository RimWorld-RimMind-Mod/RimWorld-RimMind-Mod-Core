using System.Collections.Generic;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Application.Common.Models.Client;

namespace RimMind.Application.Common.Interfaces.Client
{
    /// <summary>
    /// Public base class for <see cref="IAIClientFactory"/> extensions that want to consume
    /// the narrow read-only <see cref="IAIClientSettings"/> contract without importing
    /// <c>RimMind.Application.Common.Interfaces.Internal</c>.
    /// Keeps full source and binary compatibility with existing <see cref="IAIClientFactory"/>
    /// implementations across <c>net48</c> and <c>net10.0</c>.
    /// </summary>
    public abstract class AIClientFactoryBase : IAIClientFactory
    {
        public virtual string Id => ProviderId;
        public abstract string OwnerModId { get; }
        public abstract string ProviderId { get; }
        public abstract bool RequiresApiKey { get; }
        public abstract string DisplayLabel { get; }
        public virtual string? DefaultEndpoint => null;
        public virtual string? DefaultModelName => null;
        public virtual int OrderWeight => 100;
        public virtual bool VisibleInMenu => true;

        public abstract IAIClient Create(IAIClientSettings settings);

        IAIClient IAIClientFactory.Create(ISettingsProvider settings)
        {
            IAIClientSettings? view = settings switch
            {
                null => null,
                IAIClientSettings existing => existing,
                _ => new SettingsProviderClientView(settings)
            };
            return Create(view!);
        }

        private sealed class SettingsProviderClientView : IAIClientSettings
        {
            private readonly ISettingsProvider _inner;

            public SettingsProviderClientView(ISettingsProvider inner)
            {
                _inner = inner;
            }

            public string Provider => _inner.Provider;
            public string ApiKey => _inner.ApiKey;
            public string ApiEndpoint => _inner.ApiEndpoint;
            public string ModelName => _inner.ModelName;
            public int MaxTokens => _inner.MaxTokens;
            public float DefaultTemperature => _inner.DefaultTemperature;
            public bool ForceJsonMode => _inner.ForceJsonMode;
            public bool DebugLogging => _inner.DebugLogging;
            public bool IsConfigured => _inner.IsConfigured;
            public IReadOnlyList<BackupEndpointNode>? BackupEndpoints => _inner.BackupEndpoints;
            public string GetProviderOption(string key) => _inner.GetProviderOption(key);
        }
    }
}
