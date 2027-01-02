using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using CloudOpsProvisioner.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CloudOpsProvisioner.Tests;

[Collection("Database configuration")]
public class HomeControllerIntegrationTests : IDisposable
{
    private const string ForwardedNetworksEnvironmentVariable =
        "ForwardedHeaders__KnownNetworks";

    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public HomeControllerIntegrationTests()
    {
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");

                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<AppDbContext>();
                    services.RemoveAll<DbContextOptions<AppDbContext>>();
                    services.RemoveAll<
                        IDbContextOptionsConfiguration<AppDbContext>>();

                    services.AddDbContext<AppDbContext>(options =>
                        options.UseInMemoryDatabase(
                            Guid.NewGuid().ToString()));
                });
            });

        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task HomePage_ReturnsSuccess()
    {
        var response = await _client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task HomePage_ContainsSecurityHeaders()
    {
        var response = await _client.GetAsync("/");

        Assert.Equal("nosniff",
            response.Headers.GetValues("X-Content-Type-Options").Single());

        Assert.Equal("strict-origin-when-cross-origin",
            response.Headers.GetValues("Referrer-Policy").Single());

        Assert.Equal("camera=(), microphone=(), geolocation=()",
            response.Headers.GetValues("Permissions-Policy").Single());

        Assert.Equal("SAMEORIGIN",
            response.Headers.GetValues("X-Frame-Options").Single());

        Assert.Contains(
            "default-src 'self'",
            response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsSuccess()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Equal("Healthy", root.GetProperty("status").GetString());

        var databaseCheck = root.GetProperty("checks")
            .EnumerateArray()
            .Single(check =>
                check.GetProperty("name").GetString() == "postgresql");

        Assert.Equal("Healthy",
            databaseCheck.GetProperty("status").GetString());
    }

    [Fact]
    public async Task ReadinessEndpoint_ReturnsSuccess_WhenDatabaseIsAvailable()
    {
        var response = await _client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            "Healthy",
            document.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsUnhealthy_WhenDatabaseIsUnavailable()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");

                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:DefaultConnection"] =
                                "Host=127.0.0.1;Port=1;" +
                                "Database=cloudops_test;" +
                                "Username=test;Password=test;" +
                                "Timeout=1;Command Timeout=1;Pooling=false"
                        });
                });

                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<AppDbContext>();
                    services.RemoveAll<DbContextOptions<AppDbContext>>();
                    services.RemoveAll<
                        IDbContextOptionsConfiguration<AppDbContext>>();

                    services.AddDbContext<AppDbContext>(options =>
                        options.UseNpgsql(
                            "Host=127.0.0.1;Port=1;" +
                            "Database=cloudops_test;" +
                            "Username=test;Password=test;" +
                            "Timeout=1;Command Timeout=1;Pooling=false"));
                });
            });

        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Equal("Unhealthy", root.GetProperty("status").GetString());

        var databaseCheck = root.GetProperty("checks")
            .EnumerateArray()
            .Single(check =>
                check.GetProperty("name").GetString() == "postgresql");

        Assert.Equal("Unhealthy",
            databaseCheck.GetProperty("status").GetString());

        var readinessResponse = await client.GetAsync("/health/ready");

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            readinessResponse.StatusCode);

        using var readinessDocument = JsonDocument.Parse(
            await readinessResponse.Content.ReadAsStringAsync());

        var readinessRoot = readinessDocument.RootElement;
        Assert.Equal(
            "Unhealthy",
            readinessRoot.GetProperty("status").GetString());

        var readinessDatabaseCheck = readinessRoot.GetProperty("checks")
            .EnumerateArray()
            .Single(check =>
                check.GetProperty("name").GetString() == "postgresql");

        Assert.Equal(
            "Unhealthy",
            readinessDatabaseCheck.GetProperty("status").GetString());
    }

    [Fact]
    public async Task LivenessEndpoint_ReturnsSuccess_WhenDatabaseIsUnavailable()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");

                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:DefaultConnection"] =
                                "Host=127.0.0.1;Port=1;" +
                                "Database=cloudops_test;" +
                                "Username=test;Password=test;" +
                                "Timeout=1;Command Timeout=1;Pooling=false"
                        });
                });

                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<AppDbContext>();
                    services.RemoveAll<DbContextOptions<AppDbContext>>();
                    services.RemoveAll<
                        IDbContextOptionsConfiguration<AppDbContext>>();

                    services.AddDbContext<AppDbContext>(options =>
                        options.UseNpgsql(
                            "Host=127.0.0.1;Port=1;" +
                            "Database=cloudops_test;" +
                            "Username=test;Password=test;" +
                            "Timeout=1;Command Timeout=1;Pooling=false"));
                });
            });

        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            "Healthy",
            document.RootElement.GetProperty("status").GetString());

        Assert.Empty(
            document.RootElement.GetProperty("checks").EnumerateArray());
    }

    [Fact]
    public void ForwardedHeaders_TrustOnlyTheDefaultAlbSubnets()
    {
        using var configuredNetworks =
            SetForwardedNetworksEnvironmentVariable(null);
        using var factory = CreateForwardedHeadersFactory();

        var options = factory.Services
            .GetRequiredService<IOptions<ForwardedHeadersOptions>>()
            .Value;

        Assert.Equal(
            ForwardedHeaders.XForwardedFor |
            ForwardedHeaders.XForwardedProto,
            options.ForwardedHeaders);
        Assert.Equal(1, options.ForwardLimit);

        Assert.Equal(2, options.KnownIPNetworks.Count);
        Assert.Contains(options.KnownIPNetworks, network => network.Contains(
            IPAddress.Parse("10.20.1.15")));
        Assert.Contains(options.KnownIPNetworks, network => network.Contains(
            IPAddress.Parse("10.20.2.15")));
        Assert.DoesNotContain(options.KnownIPNetworks, network => network.Contains(
            IPAddress.Parse("10.20.3.15")));
        Assert.DoesNotContain(options.KnownIPNetworks, network => network.Contains(
            IPAddress.Parse("192.0.2.15")));
    }

    [Fact]
    public void ForwardedHeaders_UsesCustomCommaSeparatedNetworks()
    {
        using var configuredNetworks = SetForwardedNetworksEnvironmentVariable(
            "192.168.10.0/24, 192.168.20.0/24");
        using var factory = CreateForwardedHeadersFactory();

        var networks = factory.Services
            .GetRequiredService<IOptions<ForwardedHeadersOptions>>()
            .Value
            .KnownIPNetworks;

        Assert.Equal(2, networks.Count);
        Assert.Contains(networks, network => network.Contains(
            IPAddress.Parse("192.168.10.5")));
        Assert.Contains(networks, network => network.Contains(
            IPAddress.Parse("192.168.20.5")));
        Assert.DoesNotContain(networks, network => network.Contains(
            IPAddress.Parse("10.20.1.15")));
    }

    [Theory]
    [InlineData("not-a-cidr")]
    [InlineData("10.20.1.0/24,")]
    public void ForwardedHeaders_RejectsInvalidOrEmptyNetworkEntries(
        string configuredNetworks)
    {
        using var configuration = SetForwardedNetworksEnvironmentVariable(
            configuredNetworks);
        using var factory = CreateForwardedHeadersFactory();

        var exception = Assert.ThrowsAny<Exception>(
            () => factory.CreateClient());

        Assert.Contains(
            "ForwardedHeaders:KnownNetworks",
            exception.ToString());
        Assert.Contains("position", exception.ToString());
    }

    private static WebApplicationFactory<Program> CreateForwardedHeadersFactory()
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Testing"));
    }

    private static IDisposable SetForwardedNetworksEnvironmentVariable(
        string? value)
    {
        return new EnvironmentVariableScope(
            ForwardedNetworksEnvironmentVariable,
            value);
    }

    private sealed class EnvironmentVariableScope : IDisposable
    {
        private readonly string? _originalValue;
        private readonly string _name;

        public EnvironmentVariableScope(string name, string? value)
        {
            _name = name;
            _originalValue = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable(_name, _originalValue);
        }
    }

    [Fact]
    public async Task ProvisionPost_WithoutAntiForgeryToken_IsRejected()
    {
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Environment"] = "Development",
            ["AwsRegion"] = "ap-south-1",
            ["DeploymentPlatform"] = "ECS Fargate"
        });

        var response = await _client.PostAsync("/Home/Provision", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ProvisionPost_WithInvalidValues_ShowsValidationErrors()
    {
        var pageResponse = await _client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, pageResponse.StatusCode);

        var html = await pageResponse.Content.ReadAsStringAsync();

        var tokenTag = Regex.Match(
            html,
            "<input\\b[^>]*name=\"__RequestVerificationToken\"[^>]*>",
            RegexOptions.IgnoreCase);

        Assert.True(tokenTag.Success,
            "The form should contain an anti-forgery token.");

        var tokenValue = Regex.Match(
            tokenTag.Value,
            "value=\"([^\"]+)\"",
            RegexOptions.IgnoreCase);

        Assert.True(tokenValue.Success,
            "The anti-forgery token should have a value.");

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(
                tokenValue.Groups[1].Value),
            ["Environment"] = "InvalidEnvironment",
            ["AwsRegion"] = "invalid-region",
            ["DeploymentPlatform"] = "InvalidPlatform"
        });

        var response = await _client.PostAsync("/Home/Provision", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var responseHtml = await response.Content.ReadAsStringAsync();

        Assert.Contains("Choose Development, Staging, or Production.",
            responseHtml);
        Assert.Contains("Choose one of the supported AWS regions.",
            responseHtml);
        Assert.Contains("Choose ECS Fargate or Amazon EKS.",
            responseHtml);
    using (var scope = _factory.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider
            .GetRequiredService<CloudOpsProvisioner.Data.AppDbContext>();

        Assert.Empty(dbContext.ProvisioningRequests);
    }    
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
