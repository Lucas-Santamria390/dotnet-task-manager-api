using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Contracts;
using TaskManager.Api.Data;
using TaskManager.Api.Domain;
using TaskManager.Api.Services;
using TaskStatus = TaskManager.Api.Domain.TaskStatus;

namespace TaskManager.Api.Tests;

public sealed class TaskServiceTests
{
    [Fact]
    public async Task GetAsync_ClampsPageSizeToTheMaximum()
    {
        using var fixture = new ServiceFixture();
        Guid ownerId = fixture.AddUser();

        for (int index = 0; index < 3; index++)
        {
            await fixture.Service.CreateAsync(ownerId, NewRequest($"Task {index}"), CancellationToken.None);
        }

        PagedResult<TaskResponse> page = await fixture.Service.GetAsync(
            ownerId, null, null, null, page: 1, pageSize: 500, CancellationToken.None);

        Assert.Equal(TaskService.MaxPageSize, page.PageSize);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(1, page.Page);
    }

    [Fact]
    public async Task CreateAsync_TrimsTitleAndDefaultsToPending()
    {
        using var fixture = new ServiceFixture();
        Guid ownerId = fixture.AddUser();

        TaskResponse created = await fixture.Service.CreateAsync(
            ownerId,
            new CreateTaskRequest("  Write the README  ", null, null, TaskPriority.Medium),
            CancellationToken.None);

        Assert.Equal("Write the README", created.Title);
        Assert.Equal(TaskStatus.Pending, created.Status);
        Assert.Null(created.CompletedAtUtc);
    }

    [Fact]
    public async Task GetAsync_SearchIsCaseInsensitiveAndScopedToTheOwner()
    {
        using var fixture = new ServiceFixture();
        Guid ownerId = fixture.AddUser();
        Guid otherOwnerId = fixture.AddUser();

        await fixture.Service.CreateAsync(ownerId, NewRequest("Prepare the Interview"), CancellationToken.None);
        await fixture.Service.CreateAsync(ownerId, NewRequest("Buy groceries"), CancellationToken.None);
        await fixture.Service.CreateAsync(otherOwnerId, NewRequest("Interview notes from another user"), CancellationToken.None);

        PagedResult<TaskResponse> page = await fixture.Service.GetAsync(
            ownerId, null, null, "interview", page: 1, pageSize: 10, CancellationToken.None);

        Assert.Equal(1, page.TotalCount);
        Assert.Equal("Prepare the Interview", page.Items[0].Title);
    }

    [Fact]
    public async Task UpdateAsync_ForForeignTask_ReturnsNull()
    {
        using var fixture = new ServiceFixture();
        Guid ownerId = fixture.AddUser();
        Guid strangerId = fixture.AddUser();

        TaskResponse task = await fixture.Service.CreateAsync(ownerId, NewRequest("Owned task"), CancellationToken.None);

        TaskResponse? updated = await fixture.Service.UpdateAsync(
            strangerId,
            task.Id,
            new UpdateTaskRequest("Hijacked", null, TaskStatus.Completed, TaskPriority.Low, null),
            CancellationToken.None);

        Assert.Null(updated);
    }

    private static CreateTaskRequest NewRequest(string title) =>
        new(title, "Sample description", null, TaskPriority.Medium);

    private sealed class ServiceFixture : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly AppDbContext _dbContext;

        public ServiceFixture()
        {
            _connection = new SqliteConnection("Data Source=:memory:");
            _connection.Open();

            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(_connection)
                .Options;

            _dbContext = new AppDbContext(options);
            _dbContext.Database.EnsureCreated();

            Service = new TaskService(_dbContext, TimeProvider.System);
        }

        public TaskService Service { get; }

        public Guid AddUser()
        {
            var userId = Guid.NewGuid();
            var user = new AppUser
            {
                Id = userId,
                Email = $"{userId:N}@example.com",
                NormalizedEmail = $"{userId:N}@EXAMPLE.COM",
                DisplayName = "Test user",
                PasswordHash = "v1.100000.c2FsdA==.aGFzaA==",
                CreatedAtUtc = DateTime.UtcNow
            };

            _dbContext.Users.Add(user);
            _dbContext.SaveChanges();

            return userId;
        }

        public void Dispose()
        {
            _dbContext.Dispose();
            _connection.Dispose();
        }
    }
}
