using System.Runtime.CompilerServices;

namespace TaskManager.Api.Tests;

/// <summary>
/// Runs before the API entry point so the integration host starts in the Testing
/// environment with a deterministic JWT key and never touches a real database file.
/// </summary>
internal static class TestEnvironment
{
    public const string JwtKey = "integration-test-signing-key-32-bytes-minimum!";

    [ModuleInitializer]
    internal static void Initialize()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("Jwt__Key", JwtKey);
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", "Data Source=:memory:");
    }
}
