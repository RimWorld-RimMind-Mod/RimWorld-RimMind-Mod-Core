using RimMind.Application.Features.Llm;
using RimMind.Domain.Common;
using RimMind.Domain.Llm;
using RimMind.Domain.ValueObjects;

namespace RimMind.Infrastructure.Services.Clients.OpenAI
{
    /// <summary>
    /// Thin forwarding facade over <see cref="OpenAIWireCodec"/>.
    /// New code and extension modules should call <see cref="OpenAIWireCodec"/> in
    /// <c>RimMind.Application.Features.Llm</c> directly.
    /// </summary>
    public static class OpenAIRequestSerializer
    {
        public static string BuildRequestJson(
            LlmRequestEnvelope envelope,
            string modelName,
            int defaultMaxTokens,
            bool stream = false,
            bool forceJsonMode = false)
            => OpenAIWireCodec.BuildRequestJson(envelope, modelName, defaultMaxTokens, stream, forceJsonMode, omitZeroMaxTokens: false);

        public static string BuildRequestJson(
            LlmRequestEnvelope envelope,
            string modelName,
            int defaultMaxTokens,
            bool stream,
            bool forceJsonMode,
            bool omitZeroMaxTokens)
            => OpenAIWireCodec.BuildRequestJson(envelope, modelName, defaultMaxTokens, stream, forceJsonMode, omitZeroMaxTokens);

        public static Result<LlmResponse, RimMindError> ParseResponse(
            string responseBody,
            LlmRequestEnvelope? envelope = null)
            => OpenAIWireCodec.ParseResponse(responseBody, envelope);

        public static bool TryParseJson(string? value, out object? parsed)
            => OpenAIWireCodec.TryParseJson(value, out parsed);
    }
}
