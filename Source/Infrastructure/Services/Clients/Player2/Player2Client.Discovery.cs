using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RimMind.Application.Common.Interfaces;
using RimMind.Application.Common.Interfaces.Abstractions;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Application.Features.Llm;
using RimMind.Domain.ValueObjects;
using Newtonsoft.Json;
using RimWorld;
using Verse;

namespace RimMind.Infrastructure.Services.Clients.Player2
{
    public partial class Player2Client
    {
        private const int LocalHealthTimeoutSec = 2;
        private const int LocalLoginTimeoutSec = 3;

        private static readonly HttpClient SharedHttpClient = new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        private static string? _cachedLocalKey;
        private static DateTime _lastProbeUtc = DateTime.MinValue;
        private static readonly TimeSpan ProbeCooldown = TimeSpan.FromSeconds(60);
        private static Task<string?>? _activeProbeTask;
        private static readonly object _probeLock = new object();

        private static void GetDiscoveryState(out string? cachedKey, out Task<string?>? activeTask)
        {
            lock (_probeLock)
            {
                cachedKey = _cachedLocalKey;
                activeTask = _activeProbeTask;
            }
        }

        public static void ResetDiscoveryCache()
        {
            lock (_probeLock)
            {
                _cachedLocalKey = null;
                _lastProbeUtc = DateTime.MinValue;
                _activeProbeTask = null;
            }
        }

        public static Task<string?> ProbeLocalPlayer2KeyAsync(ILogSink? logSink)
        {
            lock (_probeLock)
            {
                if (!string.IsNullOrEmpty(_cachedLocalKey))
                    return Task.FromResult<string?>(_cachedLocalKey);

                if (DateTime.UtcNow - _lastProbeUtc < ProbeCooldown)
                    return Task.FromResult<string?>(null);

                if (_activeProbeTask != null && !_activeProbeTask.IsCompleted)
                    return _activeProbeTask;

                _activeProbeTask = Task.Run(async () =>
                {
                    try
                    {
                        var key = await TryGetLocalPlayer2Key(logSink).ConfigureAwait(false);
                        if (!string.IsNullOrEmpty(key))
                        {
                            lock (_probeLock)
                            {
                                _cachedLocalKey = key;
                            }
                            ShowNotification("RimMind.Infrastructure.Player2.LocalDetected");
                        }
                        else
                        {
                            lock (_probeLock)
                            {
                                _lastProbeUtc = DateTime.UtcNow;
                            }
                        }
                        return key;
                    }
                    catch (Exception ex)
                    {
                        lock (_probeLock)
                        {
                            _lastProbeUtc = DateTime.UtcNow;
                        }
                        logSink?.LogFromBackground($"[RimMind-Core] Player2 probe error: {LogSecretRedactor.ForLog(ex.Message)}");
                        return null;
                    }
                });

                return _activeProbeTask;
            }
        }

        public static void TriggerBackgroundDiscovery(Player2Client client, ISettingsProvider settings, ILogSink? logSink)
        {
            var task = ProbeLocalPlayer2KeyAsync(logSink);
            if (task.IsCompleted)
            {
                if (task.Status == TaskStatus.RanToCompletion && !string.IsNullOrEmpty(task.Result))
                {
                    client.UpdateDiscoveredKey(task.Result!, isLocal: true);
                }
            }
            else
            {
                task.ContinueWith(t =>
                {
                    if (t.Status == TaskStatus.RanToCompletion && !string.IsNullOrEmpty(t.Result))
                    {
                        client.UpdateDiscoveredKey(t.Result!, isLocal: true);
                    }
                }, TaskScheduler.Default);
            }
        }

        private static async Task<string?> TryGetLocalPlayer2Key(ILogSink? logSink)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(LocalHealthTimeoutSec));

                // 1. Health probe
                HttpResponseMessage healthResp;
                try
                {
                    healthResp = await SharedHttpClient.GetAsync($"{LocalUrl}/v1/health", cts.Token).ConfigureAwait(false);
                }
                catch
                {
                    return null;
                }

                using (healthResp)
                {
                    if (!healthResp.IsSuccessStatusCode)
                        return null;
                }

                // 2. Login probe
                using var loginCts = new CancellationTokenSource(TimeSpan.FromSeconds(LocalLoginTimeoutSec));
                using var loginContent = new StringContent("{}", Encoding.UTF8, "application/json");
                using var loginResp = await SharedHttpClient.PostAsync($"{LocalUrl}/v1/login/web/{GameClientId}", loginContent, loginCts.Token).ConfigureAwait(false);
                if (!loginResp.IsSuccessStatusCode)
                    return null;

                string body = await loginResp.Content.ReadAsStringAsync().ConfigureAwait(false);
                var response = JsonConvert.DeserializeObject<Player2LocalLoginResponse>(body);
                if (response != null && !string.IsNullOrEmpty(response.P2Key))
                {
                    logSink?.LogFromBackground("[RimMind-Core] Player2 local app authenticated successfully.");
                    return response.P2Key;
                }
                return null;
            }
            catch (Exception ex)
            {
                logSink?.LogFromBackground($"[RimMind-Core] Local Player2 detection failed: {LogSecretRedactor.ForLog(ex.Message)}");
                return null;
            }
        }

        private static string GetNotificationFallbackText(string messageKey)
        {
            if (string.Equals(messageKey, "RimMind.Infrastructure.Player2.LocalDetected", StringComparison.Ordinal))
                return "Player2 local app detected.";
            if (string.Equals(messageKey, "RimMind.Infrastructure.Player2.LocalNotFound", StringComparison.Ordinal))
                return "Player2 local app not found.";
            if (string.Equals(messageKey, "RimMind.Discovery.RestartConfirmed", StringComparison.Ordinal))
                return "Player2 connection restarted.";
            return "Player2 status updated.";
        }

        // Called from the background probe task; must hop to the main thread before touching Verse.
        private static void ShowNotification(string messageKey)
        {
            RimMind.Presentation.Api.RimMindAPI.MainThread.Post(() =>
            {
                try
                {
                    string text = messageKey.CanTranslate() ? (string)messageKey.Translate() : GetNotificationFallbackText(messageKey);
                    Messages.Message(text,
                        messageKey.Contains("LocalDetected")
                            ? MessageTypeDefOf.PositiveEvent
                            : MessageTypeDefOf.CautionInput);
                }
                catch (Exception ex) { RimMindErrors.Warn($"[RimMind-Core] Failed to show notification: {LogSecretRedactor.ForLog(ex.Message)}"); }
            });
        }
    }
}
