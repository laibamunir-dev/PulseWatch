using PulseWatch.Domain.Entities;

namespace PulseWatch.Application.Common.Diagnostics;

public sealed record DeploymentCorrelationResult(
    Guid DeploymentId,
    string Confidence,
    int MinutesSinceDeployment,
    string Summary,
    string CommitSha,
    string RepositoryFullName,
    string? AuthorName,
    string Environment);

public static class DeploymentCorrelator
{
    public const int DefaultCorrelationWindowMinutes = 45;

    public static DeploymentCorrelationResult? Evaluate(
        DeploymentEvent? recentDeployment,
        DateTime incidentStartedAtUtc,
        int maxWindowMinutes = DefaultCorrelationWindowMinutes)
    {
        if (recentDeployment is null)
        {
            return null;
        }

        if (recentDeployment.DeployedAtUtc > incidentStartedAtUtc)
        {
            return null;
        }

        var elapsed = incidentStartedAtUtc - recentDeployment.DeployedAtUtc;
        if (elapsed.TotalMinutes > maxWindowMinutes)
        {
            return null;
        }

        var minutes = Math.Max(0, (int)Math.Round(elapsed.TotalMinutes));
        var confidence = minutes <= 15 ? "High" : "Medium";
        var authorPart = string.IsNullOrWhiteSpace(recentDeployment.AuthorName)
            ? string.Empty
            : $" by {recentDeployment.AuthorName}";
        var messagePart = string.IsNullOrWhiteSpace(recentDeployment.CommitMessage)
            ? string.Empty
            : $" (\"{Truncate(recentDeployment.CommitMessage, 80)}\")";

        var summary =
            $"[{confidence} Confidence] Outage began {minutes} min after deployment of {recentDeployment.RepositoryFullName}@{recentDeployment.ShortSha}{authorPart} to {recentDeployment.Environment}{messagePart}.";

        return new DeploymentCorrelationResult(
            recentDeployment.Id,
            confidence,
            minutes,
            summary,
            recentDeployment.CommitSha,
            recentDeployment.RepositoryFullName,
            recentDeployment.AuthorName,
            recentDeployment.Environment);
    }

    private static string Truncate(string text, int maxLength)
    {
        var singleLine = text.Replace("\r", " ").Replace("\n", " ").Trim();
        return singleLine.Length <= maxLength ? singleLine : $"{singleLine[..maxLength]}...";
    }
}

public sealed record SlaBudgetResult(
    double TargetPercent,
    double ActualUptimePercent,
    int AllowedDowntimeSeconds,
    int ConsumedDowntimeSeconds,
    int RemainingErrorBudgetSeconds,
    bool IsCompliant);

public static class SlaCalculator
{
    public static SlaBudgetResult Evaluate(
        double targetPercent,
        double actualUptimePercent,
        int periodDays,
        int totalDowntimeSeconds)
    {
        var periodSeconds = (decimal)Math.Max(1, periodDays) * 86400m;
        var allowedDowntime = (int)Math.Floor(periodSeconds * ((100m - (decimal)targetPercent) / 100m));
        var consumed = Math.Max(0, totalDowntimeSeconds);
        var remaining = Math.Max(0, allowedDowntime - consumed);
        var isCompliant = actualUptimePercent >= targetPercent && consumed <= allowedDowntime;

        return new SlaBudgetResult(
            Math.Round(targetPercent, 3),
            Math.Round(actualUptimePercent, 2),
            allowedDowntime,
            consumed,
            remaining,
            isCompliant);
    }
}
