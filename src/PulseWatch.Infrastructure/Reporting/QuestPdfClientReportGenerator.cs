using PulseWatch.Application.Abstractions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PulseWatch.Infrastructure.Reporting;

public sealed class QuestPdfClientReportGenerator : IClientPdfReportGenerator
{
    static QuestPdfClientReportGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(ClientPdfReportData data)
    {
        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor(Colors.Grey.Darken3));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text(data.AgencyName).FontSize(11).SemiBold().FontColor(Colors.Blue.Darken2);
                            left.Item().Text("Website Reliability & Maintenance Report").FontSize(18).Bold().FontColor(Colors.Grey.Darken4);
                        });

                        row.ConstantItem(170).AlignRight().Column(right =>
                        {
                            right.Item().Text($"Client: {data.ClientName}").SemiBold();
                            right.Item().Text($"Period: Last {data.PeriodDays} Days").FontColor(Colors.Grey.Darken1);
                            right.Item().Text($"Generated: {data.GeneratedAtUtc:yyyy-MM-dd HH:mm} UTC").FontSize(8.5f).FontColor(Colors.Grey.Darken1);
                        });
                    });

                    col.Item().PaddingTop(8).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingVertical(14).Column(col =>
                {
                    col.Spacing(14);

                    // KPI Summary Row
                    col.Item().Row(row =>
                    {
                        row.Spacing(8);
                        AddKpiCard(row, "Overall Uptime", $"{data.OverallUptimePercentage:F2}%", Colors.Green.Darken2);
                        AddKpiCard(row, "Avg Latency", $"{data.AverageResponseTimeMs:F0} ms", Colors.Blue.Darken2);
                        AddKpiCard(row, "Monitors", data.TotalMonitors.ToString(), Colors.Grey.Darken3);
                        AddKpiCard(row, "Incidents", data.TotalIncidents.ToString(), data.TotalIncidents > 0 ? Colors.Red.Darken1 : Colors.Green.Darken2);
                        AddKpiCard(row, "Maintenance Done", data.CompletedMaintenanceCount.ToString(), Colors.Indigo.Darken2);
                    });

                    // Monitored Services Section
                    col.Item().Text("Monitored Websites & APIs").FontSize(12).Bold().FontColor(Colors.Grey.Darken4);
                    if (data.Monitors.Count == 0)
                    {
                        col.Item().Text("No monitors configured for this client.").Italic().FontColor(Colors.Grey.Darken1);
                    }
                    else
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(3);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(1.1f);
                                columns.RelativeColumn(1.3f);
                            });

                            table.Header(header =>
                            {
                                AddHeaderCell(header, "Monitor");
                                AddHeaderCell(header, "Status");
                                AddHeaderCell(header, "Uptime");
                                AddHeaderCell(header, "Avg ms");
                                AddHeaderCell(header, "Incidents");
                                AddHeaderCell(header, "SSL");
                            });

                            foreach (var m in data.Monitors)
                            {
                                AddBodyCell(table, $"{m.MonitorName}\n{m.Url}");
                                AddBodyCell(table, m.CurrentStatus);
                                AddBodyCell(table, $"{m.UptimePercentage:F2}%");
                                AddBodyCell(table, $"{m.AverageResponseTimeMs:F0}");
                                AddBodyCell(table, m.IncidentCount.ToString());
                                AddBodyCell(table, m.SslHealth);
                            }
                        });
                    }

                    // Incidents Section
                    col.Item().Text($"Incident History (Last {data.PeriodDays} Days)").FontSize(12).Bold().FontColor(Colors.Grey.Darken4);
                    if (data.Incidents.Count == 0)
                    {
                        col.Item().Text("Zero confirmed outages during this reporting period.").FontColor(Colors.Green.Darken2);
                    }
                    else
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(2);
                                columns.RelativeColumn(1.4f);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(3.4f);
                            });

                            table.Header(header =>
                            {
                                AddHeaderCell(header, "Monitor");
                                AddHeaderCell(header, "Started (UTC)");
                                AddHeaderCell(header, "Duration");
                                AddHeaderCell(header, "Diagnostic Summary");
                            });

                            foreach (var inc in data.Incidents.Take(20))
                            {
                                AddBodyCell(table, inc.MonitorName);
                                AddBodyCell(table, inc.StartedAtUtc.ToString("yyyy-MM-dd HH:mm"));
                                AddBodyCell(table, FormatDuration(inc.DurationSeconds));
                                AddBodyCell(table, inc.DiagnosticSummary);
                            }
                        });
                    }

                    // Maintenance Log Section
                    col.Item().Text("Maintenance & Reliability Work Performed").FontSize(12).Bold().FontColor(Colors.Grey.Darken4);
                    if (data.MaintenanceLogs.Count == 0)
                    {
                        col.Item().Text("No client-visible maintenance tasks logged in this period.").Italic().FontColor(Colors.Grey.Darken1);
                    }
                    else
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(1.3f);
                                columns.RelativeColumn(1.4f);
                                columns.RelativeColumn(2.2f);
                                columns.RelativeColumn(3.1f);
                            });

                            table.Header(header =>
                            {
                                AddHeaderCell(header, "Date");
                                AddHeaderCell(header, "Category");
                                AddHeaderCell(header, "Task");
                                AddHeaderCell(header, "Summary");
                            });

                            foreach (var log in data.MaintenanceLogs.Take(20))
                            {
                                var timeSuffix = log.TimeSpentMinutes.HasValue ? $" ({log.TimeSpentMinutes} min)" : string.Empty;
                                AddBodyCell(table, log.PerformedAtUtc.ToString("yyyy-MM-dd"));
                                AddBodyCell(table, log.Category);
                                AddBodyCell(table, $"{log.Title} [{log.Status}]{timeSuffix}");
                                AddBodyCell(table, log.WorkSummary);
                            }
                        });
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Generated by PulseWatch • Page ").FontSize(8.5f).FontColor(Colors.Grey.Darken1);
                    text.CurrentPageNumber().FontSize(8.5f).FontColor(Colors.Grey.Darken1);
                    text.Span(" of ").FontSize(8.5f).FontColor(Colors.Grey.Darken1);
                    text.TotalPages().FontSize(8.5f).FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf();
    }

    private static void AddKpiCard(RowDescriptor row, string label, string value, Color valueColor)
    {
        row.RelativeItem()
            .Border(1)
            .BorderColor(Colors.Grey.Lighten2)
            .Background(Colors.Grey.Lighten5)
            .Padding(8)
            .Column(c =>
            {
                c.Item().Text(label).FontSize(8).FontColor(Colors.Grey.Darken1);
                c.Item().PaddingTop(2).Text(value).FontSize(13).Bold().FontColor(valueColor);
            });
    }

    private static void AddHeaderCell(TableCellDescriptor header, string text)
    {
        header.Cell()
            .Background(Colors.Grey.Lighten3)
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten1)
            .Padding(5)
            .Text(text)
            .SemiBold()
            .FontSize(8.5f);
    }

    private static void AddBodyCell(TableDescriptor table, string text)
    {
        table.Cell()
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten3)
            .Padding(5)
            .Text(text)
            .FontSize(8.5f);
    }

    private static string FormatDuration(int seconds)
    {
        if (seconds < 60) return $"{seconds}s";
        if (seconds < 3600) return $"{seconds / 60}m {seconds % 60}s";
        return $"{seconds / 3600}h {(seconds % 3600) / 60}m";
    }
}
