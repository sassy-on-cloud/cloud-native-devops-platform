using CloudOpsProvisioner.Data;
using CloudOpsProvisioner.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

var trustedProxyNetworkConfiguration = builder.Configuration[
    "ForwardedHeaders:KnownNetworks"] ?? "10.20.1.0/24,10.20.2.0/24";
var trustedProxyNetworks = new List<System.Net.IPNetwork>();
var configuredNetworks = trustedProxyNetworkConfiguration.Split(',');

for (var index = 0; index < configuredNetworks.Length; index++)
{
    var network = configuredNetworks[index].Trim();
    if (string.IsNullOrWhiteSpace(network) ||
        !System.Net.IPNetwork.TryParse(network, out var parsedNetwork))
    {
        throw new InvalidOperationException(
            "ForwardedHeaders:KnownNetworks contains an invalid or empty " +
            $"CIDR entry at position {index + 1}.");
    }

    trustedProxyNetworks.Add(parsedNetwork);
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    foreach (var network in trustedProxyNetworks)
    {
        options.KnownIPNetworks.Add(network);
    }

    options.ForwardLimit = 1;
});

builder.Services.AddHttpsRedirection(options =>
{
    options.HttpsPort = 443;
});

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString) &&
    !builder.Environment.IsEnvironment("Testing"))
{
    throw new InvalidOperationException(
        "Database connection is missing. Configure " +
        "ConnectionStrings__DefaultConnection.");
}

builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (!string.IsNullOrWhiteSpace(connectionString))
    {
        options.UseNpgsql(connectionString);
    }
});

builder.Services.AddScoped<ProvisioningRequestStore>();

builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(
        name: "postgresql",
        tags: new[] { "db", "ready" });

var app = builder.Build();

app.UseForwardedHeaders();

if (app.Environment.IsProduction())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (app.Configuration.GetValue<bool>("Https:Enabled"))
{
    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] =
        "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] =
        "camera=(), microphone=(), geolocation=()";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "base-uri 'self'; " +
        "object-src 'none'; " +
        "frame-ancestors 'self'; " +
        "form-action 'self'; " +
        "img-src 'self' data:; " +
        "style-src 'self'; " +
        "script-src 'self'";
    context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";

    await next();
});

app.UseStaticFiles();
app.UseRouting();

var healthCheckOptions =
    new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        ResponseWriter = async (context, report) =>
        {
            context.Response.ContentType = "application/json";

            var response = new
            {
                status = report.Status.ToString(),
                checks = report.Entries.Select(entry => new
                {
                    name = entry.Key,
                    status = entry.Value.Status.ToString()
                })
            };

            await context.Response.WriteAsync(
                JsonSerializer.Serialize(response));
        }
    };

// Liveness: confirms the application process is responding.
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = healthCheckOptions.ResponseWriter
});

// Readiness: confirms the application and PostgreSQL are healthy.
app.MapHealthChecks("/health/ready", healthCheckOptions);

// Backward compatibility with the existing health endpoint.
app.MapHealthChecks("/health", healthCheckOptions);

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program { }
