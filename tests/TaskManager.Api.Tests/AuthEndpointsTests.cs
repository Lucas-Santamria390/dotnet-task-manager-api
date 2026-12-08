using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TaskManager.Api.Contracts;

namespace TaskManager.Api.Tests;

public sealed class AuthEndpointsTests : ApiTestBase
{
    [Fact]
    public async Task Register_WithValidPayload_ReturnsCreatedAndToken()
    {
        string email = UniqueEmail();

        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, password = ValidPassword, displayName = "Lucas" },
            CreateJsonOptions());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        AuthRegisterResponse? body = await response.Content.ReadFromJsonAsync<AuthRegisterResponse>(CreateJsonOptions());
        Assert.NotNull(body);
        Assert.Equal(email, body.Email);
        Assert.Equal("Lucas", body.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(body.Token));
        Assert.True(body.ExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_ReturnsConflictProblem()
    {
        string email = UniqueEmail();
        await RegisterAsync(email);

        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, password = ValidPassword, displayName = "Lucas" },
            CreateJsonOptions());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Register_WithInvalidEmail_ReturnsValidationProblem()
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/auth/register",
            new { email = "not-an-email", password = ValidPassword, displayName = "Lucas" },
            CreateJsonOptions());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Email", out _));
    }

    [Fact]
    public async Task Register_WithShortPassword_ReturnsValidationProblem()
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/auth/register",
            new { email = UniqueEmail(), password = "short", displayName = "Lucas" },
            CreateJsonOptions());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Password", out _));
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsToken()
    {
        string email = UniqueEmail();
        await RegisterAsync(email);

        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = ValidPassword },
            CreateJsonOptions());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        AuthLoginResponse? body = await response.Content.ReadFromJsonAsync<AuthLoginResponse>(CreateJsonOptions());
        Assert.NotNull(body);
        Assert.False(string.IsNullOrWhiteSpace(body.Token));
        Assert.Equal(email, body.User.Email);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsUnauthorized()
    {
        string email = UniqueEmail();
        await RegisterAsync(email);

        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = "Wr0ngPassword!" },
            CreateJsonOptions());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithUnknownUser_ReturnsUnauthorized()
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = UniqueEmail(), password = ValidPassword },
            CreateJsonOptions());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
