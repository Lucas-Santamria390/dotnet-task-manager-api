using TaskManager.Api.Contracts;
using TaskManager.Api.Services;

namespace TaskManager.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder group = app.MapGroup("/api/auth")
            .WithTags("Auth")
            .AllowAnonymous()
            .RequireRateLimiting("auth");

        group.MapPost("/register", async (
                RegisterRequest request,
                IAuthService authService,
                CancellationToken cancellationToken) =>
            {
                AuthRegisterResponse response = await authService.RegisterAsync(request, cancellationToken);
                return Results.Json(response, statusCode: StatusCodes.Status201Created);
            })
            .WithName("RegisterUser")
            .WithSummary("Registers a new user and returns a JWT.")
            .Produces<AuthRegisterResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/login", async (
                LoginRequest request,
                IAuthService authService,
                CancellationToken cancellationToken) =>
            {
                AuthLoginResponse? response = await authService.LoginAsync(request, cancellationToken);

                if (response is null)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status401Unauthorized,
                        title: "Invalid credentials",
                        detail: "The email or password is incorrect.",
                        type: "https://tools.ietf.org/html/rfc9110#section-15.5.2");
                }

                return Results.Ok(response);
            })
            .WithName("LoginUser")
            .WithSummary("Authenticates a user and returns a JWT.")
            .Produces<AuthLoginResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }
}
