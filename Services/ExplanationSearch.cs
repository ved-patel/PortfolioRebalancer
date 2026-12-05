using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PortfolioRebalancer.Data;
using PortfolioRebalancer.Models;

namespace PortfolioRebalancer.Services;

public sealed class ExplanationSearch(
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    PortfolioDbContext db,
    ILogger<ExplanationSearch> logger)
{
    private const string SystemPrompt =
        "You answer questions about a portfolio. Use the allocation figures for current percentages and for which class is largest. Use the note only to explain why a target exists. Do not recommend buys or sells.";
    public async Task<ExplanationMatch> FindAsync(string question)
    {
        var questionVector = await EmbedAsync(question);
        await using var connection = new NpgsqlConnection(PostgresConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT asset_class_name, body, (embedding <=> CAST(@question AS vector)) AS distance
            FROM asset_class_explanations
            ORDER BY embedding <=> CAST(@question AS vector)
            LIMIT 1;
            """,
            connection);
        command.Parameters.AddWithValue("question", ToVectorLiteral(questionVector));

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("No explanations are stored.");
        }

        var closeness = Math.Round(1d - reader.GetDouble(2), 3, MidpointRounding.AwayFromZero);
        return new ExplanationMatch(
            question,
            reader.GetString(0),
            (decimal)closeness,
            reader.GetString(1));
    }

    public async Task<ExplanationAnswer> ExplainAsync(string question)
    {
        var match = await FindAsync(question);
        var allocations = await CurrentAllocationsAsync();
        var prompt = $"""
            Allocations:
            {allocations}

            Note: {match.Explanation}

            Question: {match.Question}
            """;
        var answer = await CompleteAsync(prompt);
        return new ExplanationAnswer(
            match.Question,
            match.AssetClass,
            match.Closeness,
            match.Explanation,
            prompt,
            answer);
    }

    public async Task<IReadOnlyList<DriftItem>> GetDriftAsync()
    {
        var assetClasses = await db.AssetClasses
            .AsNoTracking()
            .Include(assetClass => assetClass.TargetAllocation)
            .Include(assetClass => assetClass.Holdings)
            .ToListAsync();

        return DriftCalculator.Calculate(assetClasses, 5m);
    }

    private async Task<string> CurrentAllocationsAsync()
    {
        var lines = (await GetDriftAsync())
            .Select(item =>
                $"{item.AssetClass}: current {item.CurrentPercent:0.##} percent, target {item.TargetPercent:0.##} percent, deviation {item.Deviation:0.##}");

        return string.Join('\n', lines);
    }

    private async Task<string> CompleteAsync(string prompt)
    {
        var endpoint = configuration["AzureOpenAI:Endpoint"]?.TrimEnd('/')
            ?? throw new InvalidOperationException("Azure OpenAI endpoint is missing.");
        var deployment = configuration["AzureOpenAI:ChatDeployment"]
            ?? throw new InvalidOperationException("Azure OpenAI chat deployment is missing.");
        var apiKey = configuration["AzureOpenAI:ApiKey"]
            ?? throw new InvalidOperationException("Azure OpenAI key is missing.");

        var client = httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{endpoint}/openai/deployments/{deployment}/chat/completions?api-version=2024-10-21");
        request.Headers.Add("api-key", apiKey);
        request.Content = JsonContent.Create(new
        {
            messages = new object[]
            {
                new { role = "system", content = SystemPrompt },
                new { role = "user", content = prompt }
            },
            temperature = 0,
            max_completion_tokens = 200
        });

        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Chat request failed with {(int)response.StatusCode}.");
        }

        using var document = JsonDocument.Parse(body);
        if (document.RootElement.TryGetProperty("usage", out var usage))
        {
            logger.LogInformation(
                "Chat tokens prompt={PromptTokens} completion={CompletionTokens}",
                usage.GetProperty("prompt_tokens").GetInt32(),
                usage.GetProperty("completion_tokens").GetInt32());
        }

        return document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString()
            ?? throw new InvalidOperationException("Chat response was empty.");
    }

    private async Task<double[]> EmbedAsync(string question)
    {
        var endpoint = configuration["AzureOpenAI:Endpoint"]?.TrimEnd('/')
            ?? throw new InvalidOperationException("Azure OpenAI endpoint is missing.");
        var deployment = configuration["AzureOpenAI:Deployment"]
            ?? throw new InvalidOperationException("Azure OpenAI deployment is missing.");
        var apiKey = configuration["AzureOpenAI:ApiKey"]
            ?? throw new InvalidOperationException("Azure OpenAI key is missing.");

        var client = httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{endpoint}/openai/deployments/{deployment}/embeddings?api-version=2024-10-21");
        request.Headers.Add("api-key", apiKey);
        request.Content = JsonContent.Create(new { input = question, dimensions = 1536 });

        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Embedding request failed with {(int)response.StatusCode}.");
        }

        using var document = JsonDocument.Parse(body);
        return document.RootElement
            .GetProperty("data")[0]
            .GetProperty("embedding")
            .EnumerateArray()
            .Select(number => number.GetDouble())
            .ToArray();
    }

    private string PostgresConnectionString() =>
        configuration.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException("Postgres connection string is missing.");

    private static string ToVectorLiteral(double[] values) =>
        "[" + string.Join(",", values.Select(value => value.ToString("G9", CultureInfo.InvariantCulture))) + "]";
}
