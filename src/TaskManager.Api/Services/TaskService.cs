using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Contracts;
using TaskManager.Api.Data;
using TaskManager.Api.Domain;
using TaskStatus = TaskManager.Api.Domain.TaskStatus;

namespace TaskManager.Api.Services;

public interface ITaskService
{
    Task<PagedResult<TaskResponse>> GetAsync(
        Guid ownerId,
        TaskStatus? status,
        TaskPriority? priority,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<TaskResponse?> GetByIdAsync(Guid ownerId, Guid taskId, CancellationToken cancellationToken);

    Task<TaskResponse> CreateAsync(Guid ownerId, CreateTaskRequest request, CancellationToken cancellationToken);

    Task<TaskResponse?> UpdateAsync(Guid ownerId, Guid taskId, UpdateTaskRequest request, CancellationToken cancellationToken);

    Task<TaskResponse?> CompleteAsync(Guid ownerId, Guid taskId, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid ownerId, Guid taskId, CancellationToken cancellationToken);
}

public sealed class TaskService(AppDbContext dbContext, TimeProvider timeProvider) : ITaskService
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 50;

    public async Task<PagedResult<TaskResponse>> GetAsync(
        Guid ownerId,
        TaskStatus? status,
        TaskPriority? priority,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        int currentPage = Math.Max(page, 1);
        int currentPageSize = Math.Clamp(pageSize <= 0 ? DefaultPageSize : pageSize, 1, MaxPageSize);

        IQueryable<TaskItem> query = dbContext.Tasks
            .AsNoTracking()
            .Where(task => task.OwnerId == ownerId);

        if (status is not null)
        {
            query = query.Where(task => task.Status == status.Value);
        }

        if (priority is not null)
        {
            query = query.Where(task => task.Priority == priority.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = $"%{search.Trim()}%";
            query = query.Where(task =>
                EF.Functions.Like(task.Title, term) ||
                (task.Description != null && EF.Functions.Like(task.Description, term)));
        }

        int totalCount = await query.CountAsync(cancellationToken);
        int totalPages = (int)Math.Ceiling(totalCount / (double)currentPageSize);

        List<TaskResponse> items = await query
            .OrderByDescending(task => task.CreatedAtUtc)
            .Skip((currentPage - 1) * currentPageSize)
            .Take(currentPageSize)
            .Select(task => new TaskResponse(
                task.Id,
                task.Title,
                task.Description,
                task.Status,
                task.Priority,
                task.DueDate,
                task.CreatedAtUtc,
                task.UpdatedAtUtc,
                task.CompletedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<TaskResponse>(items, currentPage, currentPageSize, totalCount, totalPages);
    }

    public async Task<TaskResponse?> GetByIdAsync(Guid ownerId, Guid taskId, CancellationToken cancellationToken)
    {
        TaskItem? task = await dbContext.Tasks
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == taskId && candidate.OwnerId == ownerId, cancellationToken);

        return task is null ? null : Map(task);
    }

    public async Task<TaskResponse> CreateAsync(Guid ownerId, CreateTaskRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        DateTime now = timeProvider.GetUtcNow().UtcDateTime;

        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Priority = request.Priority ?? TaskPriority.Medium,
            Status = TaskStatus.Pending,
            DueDate = request.DueDate,
            CreatedAtUtc = now
        };

        dbContext.Tasks.Add(task);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Map(task);
    }

    public async Task<TaskResponse?> UpdateAsync(Guid ownerId, Guid taskId, UpdateTaskRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        TaskItem? task = await dbContext.Tasks
            .SingleOrDefaultAsync(candidate => candidate.Id == taskId && candidate.OwnerId == ownerId, cancellationToken);

        if (task is null)
        {
            return null;
        }

        TaskStatus newStatus = request.Status ?? task.Status;

        task.Title = request.Title.Trim();
        task.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        task.Status = newStatus;
        task.Priority = request.Priority ?? task.Priority;
        task.DueDate = request.DueDate;
        task.UpdatedAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        task.CompletedAtUtc = newStatus == TaskStatus.Completed
            ? task.CompletedAtUtc ?? task.UpdatedAtUtc
            : null;

        await dbContext.SaveChangesAsync(cancellationToken);

        return Map(task);
    }

    public async Task<TaskResponse?> CompleteAsync(Guid ownerId, Guid taskId, CancellationToken cancellationToken)
    {
        TaskItem? task = await dbContext.Tasks
            .SingleOrDefaultAsync(candidate => candidate.Id == taskId && candidate.OwnerId == ownerId, cancellationToken);

        if (task is null)
        {
            return null;
        }

        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        task.Status = TaskStatus.Completed;
        task.CompletedAtUtc = task.CompletedAtUtc ?? now;
        task.UpdatedAtUtc = now;

        await dbContext.SaveChangesAsync(cancellationToken);

        return Map(task);
    }

    public async Task<bool> DeleteAsync(Guid ownerId, Guid taskId, CancellationToken cancellationToken)
    {
        TaskItem? task = await dbContext.Tasks
            .SingleOrDefaultAsync(candidate => candidate.Id == taskId && candidate.OwnerId == ownerId, cancellationToken);

        if (task is null)
        {
            return false;
        }

        dbContext.Tasks.Remove(task);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    private static TaskResponse Map(TaskItem task) => new(
        task.Id,
        task.Title,
        task.Description,
        task.Status,
        task.Priority,
        task.DueDate,
        task.CreatedAtUtc,
        task.UpdatedAtUtc,
        task.CompletedAtUtc);
}
