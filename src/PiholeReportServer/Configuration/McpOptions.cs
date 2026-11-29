namespace PiholeReportServer.Configuration;

public sealed class McpOptions
{
    public const string SectionName = "Mcp";

    /// <summary>Header key. Store in user-secrets or a deployment secret, not source control.</summary>
    public string ApiKey { get; set; } = "";

    public bool Enabled => !string.IsNullOrWhiteSpace(ApiKey);
}