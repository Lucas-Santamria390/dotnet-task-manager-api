using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TaskManager.Api.Data;

namespace TaskManager.Api.Tests;

/// <summary>
/// Boots the real API pipeline on top of a private in-memory SQLite database.
/// Every factory instance owns its own connection, so tests stay isolated.
/// </summary>
public sealed class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public CustomWebApplicationFactory() => _connection.Open();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = TestEnvironment.JwtKey,
                ["Jwt:Issuer"] = "TaskManager.Api",
                ["Jwt:Audience"] = "TaskManager.Api.Client",
                ["Jwt:ExpirationMinutes"] = "60",
                ["ConnectionStrings:Default"] = "Data Source=:memory:"
            });
        });

        builder.ConfigureServices(services =>
        {
            RemoveDescriptors(services, typeof(DbContextOptions<AppDbContext>));
            RemoveDescriptors(services, typeof(AppDbContext));
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        IHost host = base.CreateHost(builder);

        using IServiceScope scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();

        return host;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();
        }
    }

    private static void RemoveDescriptors(IServiceCollection services, Type serviceType)
    {
        for (int index = services.Count - 1; index >= 0; index--)
        {
            if (services[index].ServiceType == serviceType)
            {
                services.RemoveAt(index);
            }
        }
    }
}
