using System.Text.Json;
using PiholeReportServer.Services;
using Xunit;

namespace PiholeReportServer.Tests;

public class ReportMcpToolsParameterTests
{
    [Fact]
    public void Parses_a_parameter_object()
    {
        using var doc = JsonDocument.Parse("""{"client":"10.20.0.144","top":5}""");
        var values = ReportMcpTools.ParseParameters(doc.RootElement.Clone());

        Assert.Equal("10.20.0.144", values["client"]);
        Assert.Equal("5", values["top"]);
    }

    [Fact]
    public void Unwraps_a_parameter_object_sent_as_a_string()
    {
        using var doc = JsonDocument.Parse("""{"p":"{\"client\":\"10.20.0.144\"}"}""");
        var values = ReportMcpTools.ParseParameters(doc.RootElement.GetProperty("p").Clone());

        Assert.Equal("10.20.0.144", values["client"]);
    }

    [Fact]
    public void Rejects_a_string_that_is_not_json()
    {
        using var doc = JsonDocument.Parse("""{"p":"client=10.20.0.144"}""");
        var ex = Assert.Throws<InvalidOperationException>(
            () => ReportMcpTools.ParseParameters(doc.RootElement.GetProperty("p").Clone()));

        Assert.Contains("JSON object", ex.Message);
    }

    [Fact]
    public void Treats_a_missing_parameter_object_as_empty()
    {
        Assert.Empty(ReportMcpTools.ParseParameters(null));
    }
}