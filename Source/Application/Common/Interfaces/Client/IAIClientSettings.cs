using System.Collections.Generic;
using RimMind.Application.Common.Models.Client;

namespace RimMind.Application.Common.Interfaces.Client
{
    /// <summary>
    /// Narrow public read-only view of Core LLM client settings exposed to external
    /// <see cref="IAIClientFactory"/> implementations (via <see cref="AIClientFactoryBase"/>)
    /// without requiring callers to import <c>RimMind.Application.Common.Interfaces.Internal</c>.
    /// </summary>
    public interface IAIClientSettings
    {
        string Provider { get; }
        string ApiKey { get; }
        string ApiEndpoint { get; }
        string ModelName { get; }
        int MaxTokens { get; }
        float DefaultTemperature { get; }
        bool ForceJsonMode { get; }
        bool DebugLogging { get; }
        bool IsConfigured { get; }
        IReadOnlyList<BackupEndpointNode>? BackupEndpoints { get; }
        string GetProviderOption(string key);
    }
}
