using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RimMind.Application.Common.Helpers;
using RimMind.Application.Common.Interfaces;
using RimMind.Application.Common.Interfaces.Client;
using RimMind.Application.Common.Interfaces.Extension;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Application.Common.Models.Client;
using RimMind.Application.Common.Models;
using RimMind.Domain.Enums;
using RimMind.Domain.Llm;
using DomainChatMessage = RimMind.Domain.Llm.ChatMessage;
using RimMind.Presentation.Runtime;
using RimMind.Presentation.Runtime.Services;
using RimMind.Presentation.Settings;
using RimMind.Presentation.UI.Framework;
using UnityEngine;
using Verse;

namespace RimMind.Presentation.UI
{
    internal static partial class ApiTabDrawer
    {
        private static ConnectionTestOperation? _activeConnectionTest;

        private static void RunConnectionTest(
            ISettingsProvider s,
            RuntimeServiceScope runtimeScope,
            IExtensionRegistry<IAIClientFactory> providerRegistry)
        {
            if (_testPending)
                return;

            IClientManager? clientManager = runtimeScope.GetOptional<IClientManager>();
            NormalizeConnectionSettings(s);
            s.Persist();
            clientManager?.InvalidateCache();
            Log.Message(BuildConnectionDebugLine("start", s, providerRegistry, null, null));

            Func<IAIClient?> getClient = () => clientManager?.GetClient();
            string stage;
            string notConfiguredKey;
            bool requireConfiguredClient;
            if (!string.IsNullOrEmpty(AIProviderRegistry.GetSettingsTabId(s.Provider)))
            {
                stage = "extended-provider-client";
                notConfiguredKey = "RimMind.Settings.ModelService.NoActiveNodes";
                requireConfiguredClient = true;
            }
            else if (!AIProviderRegistry.RequiresApiKey(s.Provider, providerRegistry))
            {
                var customDrawer = FindProviderDrawer(ProviderDrawers.ResolveOptional(runtimeScope), s.Provider);
                stage = "keyless-provider-client";
                notConfiguredKey = customDrawer?.NotAvailableTranslationKey ?? "RimMind.Settings.Status.NotConfigured";
                requireConfiguredClient = false;
            }
            else
            {
                if (!s.IsConfigured)
                {
                    Log.Message(BuildConnectionDebugLine("provider-settings-not-configured", s, providerRegistry, null, null));
                    _testStatus = UiText.Get("RimMind.Settings.Status.NotConfigured", "Not configured");
                    _testStatusColor = Color.yellow;
                    return;
                }

                stage = "api-key-provider-client";
                notConfiguredKey = "RimMind.Settings.Status.NotConfigured";
                requireConfiguredClient = false;
            }

            RunConnectionProbe(s, providerRegistry, runtimeScope.Token, getClient, stage, notConfiguredKey, requireConfiguredClient);
        }

        private static void RunConnectionProbe(
            ISettingsProvider s,
            IExtensionRegistry<IAIClientFactory> providerRegistry,
            RuntimeGenerationToken token,
            Func<IAIClient?> getClient,
            string stage,
            string notConfiguredKey,
            bool requireConfiguredClient)
        {
            ConnectionTestOperation operation = BeginConnectionTest(token);

            // Translate on the main thread: Verse's LanguageDatabase is not thread-safe.
            string testMessage = UiText.Get("RimMind.Settings.TestMessage", "Say hi in 3 words.");
            string notConfiguredText = UiText.Get(notConfiguredKey, "Not configured");
            Color notConfiguredColor = requireConfiguredClient || notConfiguredKey == "RimMind.Settings.Status.NotConfigured"
                ? Color.yellow
                : new Color(0.9f, 0.4f, 0.4f);
            string okFormat = UiText.Get("RimMind.Settings.TestResult.Ok", "OK ({0}ms) {1} ({2} tok)");
            string failFormat = UiText.Get("RimMind.Settings.TestResult.Fail", "FAIL ({0}ms) {1}");
            string exceptionFormat = UiText.Get("RimMind.Settings.TestResult.Exception", "FAIL {0}");
            var okColor = new Color(0.4f, 0.9f, 0.4f);
            var failColor = new Color(0.9f, 0.4f, 0.4f);

            Task.Run(async () =>
            {
                try
                {
                    var client = getClient();
                    LogFromBackground(BuildConnectionDebugLine(stage, s, providerRegistry, client, client?.IsConfigured()));
                    if (client == null || (requireConfiguredClient && !client.IsConfigured()))
                    {
                        PostToMainThread(() => TryPublishConnectionTest(operation, notConfiguredText, notConfiguredColor));
                        return;
                    }

                    var envelope = new LlmRequestEnvelope
                    {
                        RequestId = "test",
                        ScenarioId = "RimMind.Test",
                        ModId = "RimMind.Test",
                        Messages = new List<DomainChatMessage> { new DomainChatMessage { Role = "user", Content = testMessage } },
                        MaxTokens = RimMindDefaults.TestConnectionMaxTokens,
                        Temperature = 0.7f,
                    };
                    var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                    var result = await client.SendAsync(envelope);
                    stopwatch.Stop();
                    long rttMs = stopwatch.ElapsedMilliseconds;
                    if (result.TryGetValue(out var response))
                    {
                        string status = SafeFormat(okFormat, rttMs, (response?.Content ?? string.Empty).Trim(), response?.TokensUsed ?? 0);
                        PostToMainThread(() => TryPublishConnectionTest(operation, status, okColor));
                    }
                    else
                    {
                        string status = SafeFormat(failFormat, rttMs, result.Error.Message);
                        PostToMainThread(() => TryPublishConnectionTest(operation, status, failColor));
                    }
                }
                catch (Exception ex)
                {
                    string safeMessage = RimMind.Infrastructure.Services.Clients.Shared.LogSanitizer.ForLog(ex.Message);
                    string status = SafeFormat(exceptionFormat, safeMessage);
                    PostToMainThread(() => TryPublishConnectionTest(operation, status, failColor));
                }
            });
        }

        private static string SafeFormat(string format, params object[] args)
        {
            try
            {
                return string.Format(format, args);
            }
            catch (FormatException)
            {
                return format + " " + string.Join(" ", args);
            }
        }

        private static ConnectionTestOperation BeginConnectionTest(RuntimeGenerationToken token)
        {
            var operation = new ConnectionTestOperation(token);
            _activeConnectionTest = operation;
            _testPending = true;
            _testStatus = UiText.Get("RimMind.Settings.Status.Testing", "Testing...");
            _testStatusColor = Color.yellow;
            return operation;
        }

        private static bool TryPublishConnectionTest(
            ConnectionTestOperation operation,
            string status,
            Color color)
        {
            if (!operation.CanPublish())
            {
                if (ReferenceEquals(_activeConnectionTest, operation))
                {
                    _activeConnectionTest = null;
                    _testPending = false;
                }
                return false;
            }

            if (!ReferenceEquals(_activeConnectionTest, operation))
                return false;

            _activeConnectionTest = null;
            _testPending = false;
            _testStatus = status;
            _testStatusColor = color;
            return true;
        }

        private sealed class ConnectionTestOperation
        {
            private readonly GenerationUiOperation _generationOperation;

            public ConnectionTestOperation(RuntimeGenerationToken runtimeToken)
            {
                _generationOperation = new GenerationUiOperation(
                    RuntimeServiceHub.Shared,
                    runtimeToken,
                    LifecycleEventSources.TestConnection);
            }

            public bool CanPublish() => _generationOperation.CanPublish();
        }

        private static void NormalizeConnectionSettings(ISettingsProvider s)
        {
            s.ApiKey = (s.ApiKey ?? string.Empty).Trim();
            s.ApiEndpoint = (s.ApiEndpoint ?? string.Empty).Trim();
            s.ModelName = (s.ModelName ?? string.Empty).Trim();
            string rawRemoteUrl = s.GetProviderOption("player2.remote_url") ?? string.Empty;
            string trimmedRemoteUrl = rawRemoteUrl.Trim();
            if (!string.Equals(rawRemoteUrl, trimmedRemoteUrl, StringComparison.Ordinal))
                s.SetProviderOption("player2.remote_url", trimmedRemoteUrl);
        }

        private static string BuildConnectionDebugLine(
            string stage,
            ISettingsProvider s,
            IExtensionRegistry<IAIClientFactory> providerRegistry,
            IAIClient? client,
            bool? configured)
        {
            string clientType = client == null ? "(null)" : client.GetType().Name;
            string configuredText = configured.HasValue ? configured.Value.ToString() : "(n/a)";
            return $"[RimMind-Core] TestConnection {stage}: provider={s.Provider}, requiresKey={AIProviderRegistry.RequiresApiKey(s.Provider, providerRegistry)}, keyLen={(s.ApiKey ?? string.Empty).Length}, endpointLen={(s.ApiEndpoint ?? string.Empty).Length}, model={s.ModelName}, client={clientType}, clientConfigured={configuredText}";
        }

        /// <summary>Marshals a background continuation to the main thread (thread-safe).</summary>
        private static void PostToMainThread(Action action)
        {
            RimMind.Presentation.Api.RimMindAPI.MainThread.Post(action);
        }

        private static void LogFromBackground(string message)
        {
            PostToMainThread(() => Log.Message(message));
        }

        internal static float EstimateApiHeight(ISettingsProvider? s = null)
        {
            int backupCount = s?.BackupEndpoints?.Count
                ?? RimMindCoreMod.Settings?.backupEndpoints?.Count
                ?? 0;
            return 1250f + backupCount * 56f + 120f;
        }

        internal static string GetProviderLabel(string p)
        {
            string? descriptorKey = AIProviderRegistry.GetDisplayLabelKey(p);
            if (!string.IsNullOrEmpty(descriptorKey))
                return UiText.Get(descriptorKey!, p);

            string key = $"RimMind.Settings.Provider.{NormalizeProviderTranslationSuffix(p)}";
            return UiText.Get(key, p);
        }

        private static string NormalizeProviderTranslationSuffix(string providerId)
        {
            return providerId?.ToLowerInvariant() switch
            {
                "openai" => "OpenAI",
                _ => providerId ?? string.Empty
            };
        }

        private static string GetAutoApplyModeLabel(FlywheelAutoApplyMode mode)
        {
            return mode switch
            {
                FlywheelAutoApplyMode.Off => UiText.Get("RimMind.UI.FlywheelAutoApply.Off", "Off"),
                FlywheelAutoApplyMode.LogOnly => UiText.Get("RimMind.UI.FlywheelAutoApply.LogOnly", "Log Only"),
                FlywheelAutoApplyMode.ApplyWithLog => UiText.Get("RimMind.UI.FlywheelAutoApply.Apply", "Apply"),
                _ => mode.ToString()
            };
        }
    }
}
