using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TaskManager.Api.Contracts;
using TaskManager.Api.Domain;

namespace TaskManager.Api.Tests;

/// <summary>Creates one isolated API host per test and provides HTTP helpers.</summary>
public abstract class ApiTestBase : IDisposable
{
    protected const string ValidPassword = "Sup3rSecret!";

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    protected ApiTestBase()
    {
        Factory = new CustomWebApplicationFactory();
        Client = Factory.CreateClient();
    }

    protected CustomWebApplicationFactory Factory { get; }

    protected HttpClient Client { get; }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        Client.Dispose();
        Factory.Dispose();
    }

    protected static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    protected async Task<AuthRegisterResponse> RegisterAsync(string? email = null, string? displayName = null)
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = email ?? UniqueEmail(),
                password = ValidPassword,
                displayName = displayName ?? "Lucas"
            },
            JsonOptions);

        response.EnsureSuccessStatusCode();

        AuthRegisterResponse? body = await response.Content.ReadFromJsonAsync<AuthRegisterResponse>(JsonOptions);
        Assert.NotNull(body);
        return body;
    }

    protected void UseToken(string? token)
    {
        Client.DefaultRequestHeaders.Authorization = token is null
            ? null
            : new AuthenticationHeaderValue("Bearer", token);
    }

    protected async Task<TaskResponse> CreateTaskAsync(
        string token,
        string title = "Write integration tests",
        TaskPriority priority = TaskPriority.High,
        string? description = "Sample description")
    {
        UseToken(token);

        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/tasks",
            new
            {
                title,
                description,
                priority = priority.ToString()
            },
            JsonOptions);

        response.EnsureSuccessStatusCode();

        TaskResponse? body = await response.Content.ReadFromJsonAsync<TaskResponse>(JsonOptions);
        Assert.NotNull(body);
        return body;
    }

    protected static JsonSerializerOptions CreateJsonOptions() => new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}
