using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace EvidencePortal.Api.Services.Ai;

public class OpenAiException(string message, int? statusCode = null) : Exception(message)
{
    public int? StatusCode { get; } = statusCode;
}

public sealed class AiResponse
{
    [JsonPropertyName("best_obligation_id")] public int? BestObligationId { get; set; }
    [JsonPropertyName("coverage")] public string Coverage { get; set; } = "none";
    [JsonPropertyName("confidence")] public int Confidence { get; set; }
    [JsonPropertyName("reasoning")] public string Reasoning { get; set; } = "";
    [JsonPropertyName("relevant_obligations")] public List<AiRelevantItem> RelevantObligations { get; set; } = [];
    [JsonPropertyName("content_readable")] public bool ContentReadable { get; set; }
}

public sealed class AiRelevantItem
{
    [JsonPropertyName("obligation_id")] public int ObligationId { get; set; }
    [JsonPropertyName("coverage")] public string Coverage { get; set; } = "none";
    [JsonPropertyName("reasoning")] public string Reasoning { get; set; } = "";
}

public class OpenAiClient(HttpClient http, IOptionsMonitor<OpenAiOptions> options)
{
    private static readonly JsonNode Schema = JsonNode.Parse("""
        {
          "type": "object",
          "properties": {
            "best_obligation_id": { "type": ["integer", "null"], "description": "id of the best matching obligation, or null" },
            "coverage": { "type": "string", "enum": ["full", "partial", "none"] },
            "confidence": { "type": "integer", "description": "0-100" },
            "reasoning": { "type": "string" },
            "relevant_obligations": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "obligation_id": { "type": "integer" },
                  "coverage": { "type": "string", "enum": ["full", "partial", "none"] },
                  "reasoning": { "type": "string" }
                },
                "required": ["obligation_id", "coverage", "reasoning"],
                "additionalProperties": false
              }
            },
            "content_readable": { "type": "boolean" }
          },
          "required": ["best_obligation_id", "coverage", "confidence", "reasoning", "relevant_obligations", "content_readable"],
          "additionalProperties": false
        }
        """)!;

    public string Model => options.CurrentValue.Model;

    public async Task<AiResponse> ClassifyAsync(string systemMessage, List<object> userParts, CancellationToken ct)
    {
        var o = options.CurrentValue;

        var body = new JsonObject
        {
            ["model"] = o.Model,
            ["messages"] = new JsonArray
            {
                new JsonObject { ["role"] = "system", ["content"] = systemMessage },
                new JsonObject { ["role"] = "user", ["content"] = JsonSerializer.SerializeToNode(userParts) },
            },
            ["response_format"] = new JsonObject
            {
                ["type"] = "json_schema",
                ["json_schema"] = new JsonObject
                {
                    ["name"] = "evidence_classification",
                    ["strict"] = true,
                    ["schema"] = Schema.DeepClone(),
                },
            },
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, o.BaseUrl.TrimEnd('/') + "/chat/completions")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.ApiKey);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new OpenAiException($"OpenAI nije odgovorio unutar {o.TimeoutSeconds} s.");
        }
        catch (HttpRequestException ex)
        {
            throw new OpenAiException($"Nije moguće spojiti se na OpenAI: {ex.Message}");
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                throw new OpenAiException(ErrorMessage(text, (int)response.StatusCode), (int)response.StatusCode);

            try
            {
                using var doc = JsonDocument.Parse(text);
                var message = doc.RootElement.GetProperty("choices")[0].GetProperty("message");

                if (message.TryGetProperty("refusal", out var refusal) && refusal.ValueKind == JsonValueKind.String)
                    throw new OpenAiException("Model je odbio odgovoriti: " + refusal.GetString());

                var content = message.GetProperty("content").GetString()
                              ?? throw new OpenAiException("Model je vratio prazan odgovor.");
                return JsonSerializer.Deserialize<AiResponse>(content)
                       ?? throw new OpenAiException("Model je vratio prazan odgovor.");
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
            {
                throw new OpenAiException("Odgovor modela nije u očekivanom formatu.");
            }
        }
    }

    private static string ErrorMessage(string body, int status)
    {
        string? detail = null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            detail = doc.RootElement.GetProperty("error").GetProperty("message").GetString();
        }
        catch { }

        var description = status switch
        {
            401 => "Neispravan API ključ (provjerite openai.json).",
            403 => "Pristup modelu nije dozvoljen za ovaj ključ.",
            404 => "Model nije pronađen (provjerite naziv modela u openai.json).",
            429 => "Prekoračen limit zahtjeva ili nema dovoljno kredita na OpenAI računu.",
            >= 500 => "OpenAI trenutno nije dostupan.",
            _ => "OpenAI je odbio zahtjev.",
        };
        return detail is null ? $"{description} (HTTP {status})" : $"{description} (HTTP {status}: {detail})";
    }
}
