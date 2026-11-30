using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using PiholeReportServer.Configuration;

namespace PiholeReportServer.Services;

public sealed class McpApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "McpApiKey";
    public const string HeaderName = "X-Api-Key";

    private readonly McpOptions _mcpOptions;

    public McpApiKeyAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder,
        IOptions<McpOptions> mcpOptions)
        : base(options, logger, encoder)
    {
        _mcpOptions = mcpOptions.Value;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!_mcpOptions.Enabled ||
            !Request.Headers.TryGetValue(HeaderName, out var values) ||
            values.Count != 1 ||
            string.IsNullOrEmpty(values[0]))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var expected = Encoding.UTF8.GetBytes(_mcpOptions.ApiKey);
        var supplied = Encoding.UTF8.GetBytes(values[0]!);
        if (expected.Length != supplied.Length || !CryptographicOperations.FixedTimeEquals(expected, supplied))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid MCP API key."));
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "mcp-api-key"), new Claim(ClaimTypes.Name, "MCP client")],
            SchemeName);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers["WWW-Authenticate"] = HeaderName;
        return Task.CompletedTask;
    }
}