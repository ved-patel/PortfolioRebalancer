namespace PortfolioRebalancer.Models;

public sealed record ExplanationQuestion(string Question);

public sealed record ExplanationMatch(
    string Question,
    string AssetClass,
    decimal Closeness,
    string Explanation);

public sealed record AgentReply(string Question, string Tool, string Answer);

public sealed record ExplanationAnswer(
    string Question,
    string AssetClass,
    decimal Closeness,
    string Explanation,
    string Prompt,
    string Answer);
