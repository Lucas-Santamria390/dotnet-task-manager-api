using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TaskManager.Api.Contracts;
using TaskManager.Api.Domain;
using TaskStatus = TaskManager.Api.Domain.TaskStatus;

namespace TaskManager.Api.Tests;

public sealed class TasksEndpointsTests : ApiTestBase
{
    [Fact]
    public async Task ListTasks_WithoutToken_ReturnsUnauthorized()
    {
        HttpResponseMessage response = await Client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateTask_ReturnsCreatedWithLocation()
    {
        AuthRegisterResponse user = await RegisterAsync();

        UseToken(user.Token);
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/tasks",
            new { title = "Prepare the interview", description = "Review EF Core", priority = "High" },
            CreateJsonOptions());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        TaskResponse? body = await response.Content.ReadFromJsonAsync<TaskResponse>(CreateJsonOptions());
        Assert.NotNull(body);
        Assert.Equal(TaskStatus.Pending, body.Status);
        Assert.Equal(TaskPriority.High, body.Priority);
        Assert.Equal($"/api/tasks/{body.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task CreateTask_WithEmptyTitle_ReturnsValidationProblem()
    {
        AuthRegisterResponse user = await RegisterAsync();

        UseToken(user.Token);
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/tasks",
            new { title = "", priority = "High" },
            CreateJsonOptions());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Title", out _));
    }

    [Fact]
    public async Task ListTasks_ReturnsOnlyTheAuthenticatedUsersTasks()
    {
        AuthRegisterResponse first = await RegisterAsync();
        AuthRegisterResponse second = await RegisterAsync();

        await CreateTaskAsync(first.Token, "First user task A");
        await CreateTaskAsync(first.Token, "First user task B");
        await CreateTaskAsync(second.Token, "Second user task");

        UseToken(first.Token);
        HttpResponseMessage response = await Client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        PagedResult<TaskResponse>? page = await response.Content.ReadFromJsonAsync<PagedResult<TaskResponse>>(CreateJsonOptions());
        Assert.NotNull(page);
        Assert.Equal(2, page.TotalCount);
        Assert.All(page.Items, item => Assert.StartsWith("First user task", item.Title));
    }

    [Fact]
    public async Task GetTask_FromAnotherUser_ReturnsNotFound()
    {
        AuthRegisterResponse owner = await RegisterAsync();
        AuthRegisterResponse stranger = await RegisterAsync();
        TaskResponse task = await CreateTaskAsync(owner.Token);

        UseToken(stranger.Token);
        HttpResponseMessage response = await Client.GetAsync($"/api/tasks/{task.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateTask_ReturnsUpdatedTask()
    {
        AuthRegisterResponse user = await RegisterAsync();
        TaskResponse task = await CreateTaskAsync(user.Token);

        UseToken(user.Token);
        HttpResponseMessage response = await Client.PutAsJsonAsync(
            $"/api/tasks/{task.Id}",
            new
            {
                title = "Updated title",
                description = "Updated description",
                status = "InProgress",
                priority = "Medium"
            },
            CreateJsonOptions());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        TaskResponse? body = await response.Content.ReadFromJsonAsync<TaskResponse>(CreateJsonOptions());
        Assert.NotNull(body);
        Assert.Equal("Updated title", body.Title);
        Assert.Equal(TaskStatus.InProgress, body.Status);
        Assert.Equal(TaskPriority.Medium, body.Priority);
        Assert.NotNull(body.UpdatedAtUtc);
    }

    [Fact]
    public async Task CompleteTask_MarksTaskAsCompleted()
    {
        AuthRegisterResponse user = await RegisterAsync();
        TaskResponse task = await CreateTaskAsync(user.Token);

        UseToken(user.Token);
        HttpResponseMessage response = await Client.PatchAsync($"/api/tasks/{task.Id}/complete", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        TaskResponse? body = await response.Content.ReadFromJsonAsync<TaskResponse>(CreateJsonOptions());
        Assert.NotNull(body);
        Assert.Equal(TaskStatus.Completed, body.Status);
        Assert.NotNull(body.CompletedAtUtc);
    }

    [Fact]
    public async Task DeleteTask_ReturnsNoContentAndRemovesTheTask()
    {
        AuthRegisterResponse user = await RegisterAsync();
        TaskResponse task = await CreateTaskAsync(user.Token);

        UseToken(user.Token);
        HttpResponseMessage deleteResponse = await Client.DeleteAsync($"/api/tasks/{task.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        HttpResponseMessage getResponse = await Client.GetAsync($"/api/tasks/{task.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task DeleteTask_FromAnotherUser_ReturnsNotFound()
    {
        AuthRegisterResponse owner = await RegisterAsync();
        AuthRegisterResponse stranger = await RegisterAsync();
        TaskResponse task = await CreateTaskAsync(owner.Token);

        UseToken(stranger.Token);
        HttpResponseMessage response = await Client.DeleteAsync($"/api/tasks/{task.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ListTasks_FiltersByStatusAndPriorityAndClampsPageSize()
    {
        AuthRegisterResponse user = await RegisterAsync();
        await CreateTaskAsync(user.Token, "Prepare the interview", TaskPriority.High);
        await CreateTaskAsync(user.Token, "Buy groceries", TaskPriority.Low);
        await CreateTaskAsync(user.Token, "Interview notes", TaskPriority.High);

        UseToken(user.Token);
        HttpResponseMessage response = await Client.GetAsync(
            "/api/tasks?status=Pending&priority=High&search=interview&page=1&pageSize=500");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        PagedResult<TaskResponse>? page = await response.Content.ReadFromJsonAsync<PagedResult<TaskResponse>>(CreateJsonOptions());
        Assert.NotNull(page);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(50, page.PageSize);
        Assert.Equal(1, page.Page);
    }

    [Fact]
    public async Task CreateTask_WithMalformedJson_ReturnsBadRequestProblem()
    {
        AuthRegisterResponse user = await RegisterAsync();

        UseToken(user.Token);
        using var content = new StringContent("{not-json", System.Text.Encoding.UTF8, "application/json");
        HttpResponseMessage response = await Client.PostAsync("/api/tasks", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, problem.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Health_ReturnsOkWithDatabaseUp()
    {
        HttpResponseMessage response = await Client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ok", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("up", body.RootElement.GetProperty("database").GetString());
    }
}
