using CloudOpsProvisioner.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CloudOpsProvisioner.Tests;

[CollectionDefinition(
    "Database configuration",
    DisableParallelization = true)]
public sealed class DatabaseConfigurationCollection
{
}

[Collection("Database configuration")]
public class DatabaseConfigurationIntegrationTests
{
    private const string ConnectionStringEnvironmentVariable =
        "ConnectionStrings__DefaultConnection";

    [Fact]
    public void ProductionStartup_RejectsMissingDatabaseConfiguration()
    {
        using var connectionString = SetConnectionString(string.Empty);
        using var factory = CreateProductionFactory();

        var exception = Assert.ThrowsAny<Exception>(
            () => factory.CreateClient());

        Assert.Contains(
            "ConnectionStrings__DefaultConnection",
            exception.ToString());
    }

    [Fact]
    public void ProductionStartup_AcceptsConfiguredPostgresConnection()
    {
        using var connectionString = SetConnectionString(
            "Host=localhost;Database=cloudops_test;" +
            "Username=test;Password=test");
        using var factory = CreateProductionFactory();

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Equal(
            "Npgsql.EntityFrameworkCore.PostgreSQL",
            dbContext.Database.ProviderName);
    }

    private static WebApplicationFactory<Program> CreateProductionFactory()
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
            });
    }

    private static IDisposable SetConnectionString(string connectionString)
    {
        return new EnvironmentVariableScope(
            ConnectionStringEnvironmentVariable,
            connectionString);
    }

    private sealed class EnvironmentVariableScope : IDisposable
    {
        private readonly string? _originalValue;
        private readonly string _name;

        public EnvironmentVariableScope(string name, string value)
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
}
