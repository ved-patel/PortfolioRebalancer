using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using PortfolioRebalancer.Models;

namespace PortfolioRebalancer.Services;

public sealed class PortfolioAgent(
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    ExplanationSearch search)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<AgentReply> AskAsync(string question)
    {
        var tools = new List<string>();
        using var first = await PostAsync(new
        {
            model = Model(),
            input = question,
            agent_reference = AgentReference()
        });

        var current = first;
        for (var turn = 0; turn < 4; turn++)
        {
            var calls = FunctionCalls(current).ToList();
            if (calls.Count == 0)
            {
                return new AgentReply(question, string.Join(", ", tools), MessageText(current));
            }

            var outputs = new JsonArray();
            foreach (var call in calls)
            {
                tools.Add(call.Name);
                outputs.Add(new JsonObject
                {
                    ["type"] = "function_call_output",
                    ["call_id"] = call.CallId,
                    ["output"] = await RunToolAsync(call.Name, call.Arguments, question)
                });
            }

            var next = await PostAsync(new JsonObject
            {
                ["model"] = Model(),
                ["previous_response_id"] = current.RootElement.GetProperty("id").GetString(),
                ["input"] = outputs,
                ["agent_reference"] = JsonSerializer.SerializeToNode(AgentReference(), JsonOptions)
            });
            if (!ReferenceEquals(current, first))
            {
                current.Dispose();
            }

            current = next;
        }

        current.Dispose();
        throw new InvalidOperationException("The agent did not finish.");
    }

    private async Task<string> RunToolAsync(string name, string arguments, string question)
    {
        if (name == "get_drift")
        {
            var drift = await search.GetDriftAsync();
            return JsonSerializer.Serialize(drift, JsonOptions);
        }

        if (name == "explain_drift")
        {
            var toolQuestion = question;
            using var args = JsonDocument.Parse(string.IsNullOrWhiteSpace(arguments) ? "{}" : arguments);
            if (args.RootElement.TryGetProperty("question", out var value)
                && value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(value.GetString()))
            {
                toolQuestion = value.GetString()!;
            }

            var explained = await search.ExplainAsync(toolQuestion);
            return explained.Answer;
        }

        return $"Unknown tool {name}.";
    }

    private async Task<JsonDocument> PostAsync(object body)
    {
        var client = httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{ProjectEndpoint()}/openai/v1/responses");
        request.Headers.Add("api-key", ApiKey());
        request.Content = body switch
        {
            JsonObject node => new StringContent(node.ToJsonString(), System.Text.Encoding.UTF8, "application/json"),
            _ => JsonContent.Create(body)
        };

        using var response = await client.SendAsync(request);
        var payload = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Agent request failed with {(int)response.StatusCode}.");
        }

        return JsonDocument.Parse(payload);
    }

    private static IEnumerable<(string Name, string CallId, string Arguments)> FunctionCalls(JsonDocument document)
    {
        foreach (var item in document.RootElement.GetProperty("output").EnumerateArray())
        {
            if (item.GetProperty("type").GetString() != "function_call")
            {
                continue;
            }

            yield return (
                item.GetProperty("name").GetString() ?? "",
                item.GetProperty("call_id").GetString() ?? "",
                item.GetProperty("arguments").GetString() ?? "{}");
        }
    }

    private static string MessageText(JsonDocument document)
    {
        foreach (var item in document.RootElement.GetProperty("output").EnumerateArray())
        {
            if (item.GetProperty("type").GetString() != "message")
            {
                continue;
            }

            if (!item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var part in content.EnumerateArray())
            {
                if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                {
                    return text.GetString() ?? "";
                }
            }
        }

        return "";
    }

    private object AgentReference() => new { name = AgentName(), type = "agent_reference" };

    private string ProjectEndpoint() =>
        configuration["Foundry:ProjectEndpoint"]?.TrimEnd('/')
        ?? throw new InvalidOperationException("Foundry project endpoint is missing.");

    private string ApiKey() =>
        configuration["Foundry:ApiKey"]
        ?? throw new InvalidOperationException("Foundry key is missing.");

    private string AgentName() => configuration["Foundry:AgentName"] ?? "portfolio-agent";

    private string Model() => configuration["Foundry:Model"] ?? "gpt-4.1-mini";
}
