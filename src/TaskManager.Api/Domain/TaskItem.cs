namespace TaskManager.Api.Domain;

public sealed class TaskItem
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public AppUser? Owner { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public TaskStatus Status { get; set; }
    public TaskPriority Priority { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}
