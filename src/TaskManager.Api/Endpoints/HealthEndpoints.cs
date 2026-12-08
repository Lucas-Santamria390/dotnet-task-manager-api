using TaskManager.Api.Data;

namespace TaskManager.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet("/health", async (AppDbContext dbContext, CancellationToken cancellationToken) =>
            {
                bool canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);

                if (!canConnect)
                {
                    return Results.Json(
                        new { status = "degraded", database = "down" },
                        statusCode: StatusCodes.Status503ServiceUnavailable);
                }

                return Results.Ok(new { status = "ok", database = "up" });
            })
            .WithTags("Health")
            .AllowAnonymous()
            .WithName("HealthCheck")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status503ServiceUnavailable);

        return app;
    }
}
