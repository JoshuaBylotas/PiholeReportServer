using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PiholeReportServer.Configuration;
using PiholeReportServer.Services;
using System.Text.Encodings.Web;
using Xunit;

namespace PiholeReportServer.Tests;

public class McpApiKeyAuthenticationTests
{
    [Theory]
    [InlineData("test-secret", true)]
    [InlineData("wrong-secret", false)]
    [InlineData("", false)]
    public async Task Authenticates_only_when_header_matches_configured_key(string suppliedKey, bool expected)
    {
        var options = new TestOptionsMonitor<AuthenticationSchemeOptions>(new());
        var handler = new McpApiKeyAuthenticationHandler(
            options,
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            Options.Create(new McpOptions { ApiKey = "test-secret" }));
        var context = new DefaultHttpContext();
        if (suppliedKey.Length > 0)
        {
            context.Request.Headers[McpApiKeyAuthenticationHandler.HeaderName] = suppliedKey;
        }

        await handler.InitializeAsync(
            new AuthenticationScheme(McpApiKeyAuthenticationHandler.SchemeName, null, typeof(McpApiKeyAuthenticationHandler)),
            context);
        var result = await handler.AuthenticateAsync();

        Assert.Equal(expected, result.Succeeded);
    }

    [Fact]
    public async Task Blank_configured_key_never_authenticates()
    {
        var options = new TestOptionsMonitor<AuthenticationSchemeOptions>(new());
        var handler = new McpApiKeyAuthenticationHandler(
            options,
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            Options.Create(new McpOptions { ApiKey = "" }));
        var context = new DefaultHttpContext();
        context.Request.Headers[McpApiKeyAuthenticationHandler.HeaderName] = "anything";

        await handler.InitializeAsync(
            new AuthenticationScheme(McpApiKeyAuthenticationHandler.SchemeName, null, typeof(McpApiKeyAuthenticationHandler)),
            context);

        Assert.False((await handler.AuthenticateAsync()).Succeeded);
    }

    private sealed class TestOptionsMonitor<T>(T value) : IOptionsMonitor<T> where T : class
    {
        public T CurrentValue => value;
        public T Get(string? name) => value;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}