using System.Text;
using FluentAssertions;
using PulseWatch.Application.Abstractions;
using PulseWatch.Infrastructure.Reporting;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class PdfReportGeneratorTests
{
    [Fact]
    public void Generate_ReturnsValidPdfDocumentBytes()
    {
        var generator = new QuestPdfClientReportGenerator();
        var now = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

        var data = new ClientPdfReportData(
            AgencyName: "PulseWatch Digital Agency",
            ClientName: "Acme Commerce",
            ClientEmail: "cto@acme.example",
            PeriodDays: 30,
            GeneratedAtUtc: now,
            OverallUptimePercentage: 99.94,
            AverageResponseTimeMs: 185.2,
            TotalMonitors: 2,
            TotalIncidents: 1,
            TotalDowntimeSeconds: 240,
            CompletedMaintenanceCount: 1,
            Monitors:
            [
                new ClientPdfMonitorRow("Storefront", "https://acme.example", "Up", 99.98, 160, 0, 0, "Healthy"),
                new ClientPdfMonitorRow("Checkout API", "https://api.acme.example/health", "Up", 99.90, 210.4, 1, 240, "Healthy")
            ],
            Incidents:
            [
                new ClientPdfIncidentRow("Checkout API", "Http5xx", "Resolved", now.AddDays(-4), 240, "Server returned HTTP 502.")
            ],
            MaintenanceLogs:
            [
                new ClientPdfMaintenanceRow(now.AddDays(-2), "SecurityPatch", "TLS & Nginx Patch", "Completed", "Upgraded Nginx and rotated TLS config.", 35)
            ]);

        var pdfBytes = generator.Generate(data);

        pdfBytes.Should().NotBeEmpty();
        Encoding.ASCII.GetString(pdfBytes, 0, 5).Should().Be("%PDF-");
    }
}
