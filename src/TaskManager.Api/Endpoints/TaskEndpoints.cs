using System.Security.Claims;
using TaskManager.Api.Common;
using TaskManager.Api.Contracts;
using TaskManager.Api.Domain;
using TaskManager.Api.Services;
using TaskStatus = TaskManager.Api.Domain.TaskStatus;

namespace TaskManager.Api.Endpoints;

public static class TaskEndpoints
{
    private const string TaskNotFoundType = "https://tools.ietf.org/html/rfc9110#section-15.5.5";

    public static IEndpointRouteBuilder MapTaskEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder group = app.MapGroup("/api/tasks")
            .WithTags("Tasks")
            .RequireAuthorization();

        group.MapGet("", async (
                ITaskService taskService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken,
                TaskStatus? status,
                TaskPriority? priority,
                string? search,
                int page = 1,
                int pageSize = 10) =>
            {
                PagedResult<TaskResponse> result = await taskService.GetAsync(
                    user.GetUserId(),
                    status,
                    priority,
                    search,
                    page,
                    pageSize,
                    cancellationToken);

                return Results.Ok(result);
            })
            .WithName("ListTasks")
            .WithSummary("Lists the authenticated user's tasks with optional filters and pagination.")
            .Produces<PagedResult<TaskResponse>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapGet("/{id:guid}", async (
                Guid id,
                ITaskService taskService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                TaskResponse? task = await taskService.GetByIdAsync(user.GetUserId(), id, cancellationToken);

                return task is null
                    ? NotFound()
                    : Results.Ok(task);
            })
            .WithName("GetTask")
            .Produces<TaskResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("", async (
                CreateTaskRequest request,
                ITaskService taskService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                TaskResponse created = await taskService.CreateAsync(user.GetUserId(), request, cancellationToken);
                return Results.Created($"/api/tasks/{created.Id}", created);
            })
            .WithName("CreateTask")
            .WithSummary("Creates a task for the authenticated user.")
            .Produces<TaskResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        group.MapPut("/{id:guid}", async (
                Guid id,
                UpdateTaskRequest request,
                ITaskService taskService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                TaskResponse? updated = await taskService.UpdateAsync(user.GetUserId(), id, request, cancellationToken);

                return updated is null
                    ? NotFound()
                    : Results.Ok(updated);
            })
            .WithName("UpdateTask")
            .Produces<TaskResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch("/{id:guid}/complete", async (
                Guid id,
                ITaskService taskService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                TaskResponse? completed = await taskService.CompleteAsync(user.GetUserId(), id, cancellationToken);

                return completed is null
                    ? NotFound()
                    : Results.Ok(completed);
            })
            .WithName("CompleteTask")
            .WithSummary("Marks a task as completed.")
            .Produces<TaskResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}", async (
                Guid id,
                ITaskService taskService,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                bool deleted = await taskService.DeleteAsync(user.GetUserId(), id, cancellationToken);
                return deleted ? Results.NoContent() : NotFound();
            })
            .WithName("DeleteTask")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    // Tasks that belong to another user are reported as 404 to avoid leaking their existence.
    private static IResult NotFound() => Results.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "Task not found",
        detail: "No task with this id exists for the current user.",
        type: TaskNotFoundType);
}
