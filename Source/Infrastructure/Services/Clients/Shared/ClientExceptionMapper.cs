using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using RimMind.Application.Common.Interfaces.Abstractions;
using RimMind.Application.Features.Llm;
using RimMind.Domain.Llm;
using RimMind.Domain.ValueObjects;

namespace RimMind.Infrastructure.Services.Clients.Shared
{
    /// <summary>
    /// Maps client exceptions to <see cref="RimMindError"/> results with consistent logging.
    /// Eliminates duplicate 3-catch patterns across OpenAI and Player2 clients.
    /// </summary>
    internal static class ClientExceptionMapper
    {
        /// <summary>
        /// Maps an exception to a Result error using the standard client error hierarchy:
        /// <list type="bullet">
        /// <item><see cref="OperationCanceledException"/> while <paramref name="callerToken"/> is cancelled → <see cref="RimMindErrors.Cancelled"/></item>
        /// <item><see cref="OperationCanceledException"/> / <see cref="TimeoutException"/> otherwise (our own per-request timeout fired) → <see cref="RimMindErrors.Timeout"/>,
        /// which the circuit breaker counts and failover wrappers treat as retryable</item>
        /// <item><see cref="HttpTransport.HttpException"/> → <see cref="RimMindErrors.ClientTransient"/> or <see cref="RimMindErrors.ClientPermanent"/> based on StatusCode</item>
        /// <item>Network failures (<see cref="HttpRequestException"/>, <see cref="IOException"/>) → <see cref="RimMindErrors.ClientTransient"/></item>
        /// <item>Other exceptions → <see cref="RimMindErrors.Internal"/> (or ClientTransient if <paramref name="useClientTransientForGeneric"/> is true)</item>
        /// </list>
        /// Logged and returned messages are redacted and truncated (<see cref="LogSecretRedactor"/>).
        /// </summary>
        public static Result<LlmResponse, RimMindError> MapException(
            Exception ex,
            string clientName,
            string requestId,
            string operationLabel,
            ILogSink? logSink,
            bool useClientTransientForGeneric = false,
            CancellationToken callerToken = default)
        {
            string logPrefix = $"{clientName} {operationLabel}";

            if (ex is OperationCanceledException)
            {
                if (callerToken.IsCancellationRequested)
                {
                    logSink?.LogFromBackground($"[RimMind-Core] {logPrefix} cancelled ({requestId})", isWarning: false);
                    return Result<LlmResponse, RimMindError>.Err(RimMindErrors.Cancelled());
                }

                logSink?.LogFromBackground($"[RimMind-Core] {logPrefix} timed out ({requestId})", isWarning: true);
                return Result<LlmResponse, RimMindError>.Err(
                    RimMindErrors.Timeout($"{clientName} {operationLabel} timed out ({requestId})"));
            }

            if (ex is TimeoutException)
            {
                logSink?.LogFromBackground($"[RimMind-Core] {logPrefix} timed out ({requestId}): {LogSecretRedactor.ForLog(ex.Message)}", isWarning: true);
                return Result<LlmResponse, RimMindError>.Err(
                    RimMindErrors.Timeout($"{clientName} {operationLabel} timed out ({requestId})"));
            }

            if (ex is HttpTransport.HttpException httpEx)
            {
                logSink?.LogFromBackground($"[RimMind-Core] {logPrefix} failed ({requestId}): {httpEx.Message}", isWarning: true);
                if (IsContentModerationResponse(httpEx.StatusCode, httpEx.ClassificationText))
                {
                    return Result<LlmResponse, RimMindError>.Err(
                        RimMindErrors.ContentFiltered(httpEx.Message, httpEx));
                }
                return Result<LlmResponse, RimMindError>.Err(
                    IsTransientHttpFailure(httpEx)
                        ? RimMindErrors.ClientTransient(httpEx.Message, httpEx)
                        : RimMindErrors.ClientPermanent(httpEx.Message, httpEx));
            }

            string safeMessage = LogSecretRedactor.ForLog(ex.Message);
            logSink?.LogFromBackground($"[RimMind-Core] {logPrefix} failed ({requestId}): {safeMessage}", isWarning: true);

            if (ex is HttpRequestException || ex is IOException || ex is System.Net.WebException || ex is System.Net.Sockets.SocketException)
                return Result<LlmResponse, RimMindError>.Err(RimMindErrors.ClientTransient(safeMessage, ex));

            if (useClientTransientForGeneric)
                return Result<LlmResponse, RimMindError>.Err(RimMindErrors.ClientTransient(safeMessage, ex));
            return Result<LlmResponse, RimMindError>.Err(RimMindErrors.Internal($"{clientName} {operationLabel} failed: {safeMessage}", ex));
        }

        /// <summary>
        /// Status/keyword classification shared by buffered and streaming paths:
        /// 401/402/403 and quota/auth keywords are permanent; 408/429/5xx and rate-limit/queue keywords are transient.
        /// </summary>
        internal static bool IsTransientHttpFailure(HttpTransport.HttpException httpEx)
            => HttpErrorClassifier.IsTransientHttpFailure(httpEx.StatusCode, httpEx.ClassificationText);

        internal static bool IsContentModerationResponse(int statusCode, string? responseBody)
            => HttpErrorClassifier.IsContentModerationResponse(statusCode, responseBody);

        internal static bool IsContentFilteredHttpFailure(Exception? ex)
            => ex is HttpTransport.HttpException httpEx &&
               HttpErrorClassifier.IsContentModerationResponse(httpEx.StatusCode, httpEx.ClassificationText);
    }
}
