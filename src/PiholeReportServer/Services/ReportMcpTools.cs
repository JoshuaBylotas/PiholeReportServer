using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using PiholeReportServer.Configuration;
using PiholeReportServer.Models;

namespace PiholeReportServer.Services;

[McpServerToolType]
public sealed class ReportMcpTools
{
    private const int HardRowLimit = 500;

    private readonly ReportCatalog _catalog;
    private readonly ReportRunner _runner;
    private readonly ReportingOptions _options;

    public ReportMcpTools(ReportCatalog catalog, ReportRunner runner, IOptions<ReportingOptions> options)
    {
        _catalog = catalog;
        _runner = runner;
        _options = options.Value;
    }

    [McpServerTool(Name = "list_reports", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("List published read-only reports, with IDs, summaries, and parameter requirements.")]
    public object ListReports() => _catalog.All().Select(report => new
    {
        report.Id,
        report.Title,
        report.Summary,
        report.Category,
        Parameters = report.Parameters.Select(parameter => new
        {
            parameter.Name,
            parameter.Label,
            Type = parameter.Kind.ToString(),
            parameter.Required,
            parameter.Default,
            Choices = parameter.Kind == ParameterKind.Choice ? parameter.Choices : null,
            parameter.Help,
        }),
    }).ToArray();

    [McpServerTool(Name = "run_report", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("Run a published read-only report by ID. Parameters are JSON scalar values keyed by declared parameter names. Date/time values are UTC. Results are row-capped.")]
    public async Task<object> RunReport(
        [Description("Report ID returned by list_reports.")] string reportId,
        [Description("Optional JSON object of parameter values keyed by parameter name.")] JsonElement? parameters = null,
        [Description("Maximum rows to return. Clamped to the configured MCP limit.")] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reportId) || reportId.Length > 100)
        {
            throw new InvalidOperationException("A valid report ID is required.");
        }

        var report = _catalog.Find(reportId);
        if (report is null)
        {
            throw new InvalidOperationException("Unknown report ID. Call list_reports to see available reports.");
        }

        var values = ParseParameters(parameters);
        foreach (var name in values.Keys)
        {
            if (!report.Parameters.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"'{name}' is not a parameter of report '{report.Id}'.");
            }
        }

        foreach (var parameter in report.Parameters)
        {
            var wasSupplied = values.TryGetValue(parameter.Name, out var actual);
            if (!wasSupplied && !string.IsNullOrWhiteSpace(parameter.Default))
            {
                actual = ReportCatalog.ResolveDefault(parameter, DateTime.UtcNow);
                values[parameter.Name] = actual;
            }

            if (parameter.Required && string.IsNullOrWhiteSpace(actual))
            {
                throw new InvalidOperationException($"Parameter '{parameter.Name}' is required for report '{report.Id}'.");
            }

            if (actual is not null)
            {
                ValidateParameter(parameter, actual);
            }
        }
        var rowLimit = Math.Clamp(_options.McpMaxRows, 1, HardRowLimit);
        var rowCap = Math.Clamp(limit, 1, rowLimit);
        var result = await _runner.RunReportAsync(report, values, rowCap, cancellationToken);

        return new
        {
            Report = new { report.Id, report.Title, report.Summary },
            TimeZone = "UTC",
            Parameters = values,
            Columns = result.Columns,
            Rows = result.Rows.Select(row => row.Select(ToJsonValue).ToArray()).ToArray(),
            RowCount = result.Rows.Count,
            result.Truncated,
            RowLimit = rowCap,
            ElapsedMilliseconds = result.Elapsed.TotalMilliseconds,
        };
    }

    private static void ValidateParameter(ReportParameter parameter, string value)
    {
        var valid = parameter.Kind switch
        {
            ParameterKind.Date => DateTime.TryParseExact(
                value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            ParameterKind.DateTime => DateTime.TryParse(
                value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _),
            ParameterKind.Int => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            ParameterKind.Choice => parameter.Choices.Contains(value, StringComparer.OrdinalIgnoreCase),
            _ => true,
        };

        if (!valid)
        {
            throw new InvalidOperationException($"'{value}' is not a valid {parameter.Kind} value for '{parameter.Name}'.");
        }
    }
    private static Dictionary<string, string?> ParseParameters(JsonElement? input)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (input is null || input.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return values;
        }

        if (input.Value.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("Parameters must be a JSON object.");
        }

        foreach (var property in input.Value.EnumerateObject())
        {
            if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
            {
                throw new InvalidOperationException($"Parameter '{property.Name}' must be a scalar value.");
            }

            values[property.Name] = property.Value.ValueKind switch
            {
                JsonValueKind.Null => null,
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.Number => property.Value.GetRawText(),
                JsonValueKind.True => bool.TrueString,
                JsonValueKind.False => bool.FalseString,
                _ => throw new InvalidOperationException($"Parameter '{property.Name}' has an unsupported value."),
            };
        }

        return values;
    }

    private static object? ToJsonValue(object? value) => value switch
    {
        null => null,
        DateTime dateTime => dateTime.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset dateTimeOffset => dateTimeOffset.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        byte[] bytes => Convert.ToBase64String(bytes),
        _ => value,
    };
}