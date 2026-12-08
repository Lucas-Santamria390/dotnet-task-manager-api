using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Common;
using TaskManager.Api.Contracts;
using TaskManager.Api.Data;
using TaskManager.Api.Domain;

namespace TaskManager.Api.Services;

public interface IAuthService
{
    Task<AuthRegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<AuthLoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
}

public sealed class AuthService(
    AppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    TimeProvider timeProvider) : IAuthService
{
    public async Task<AuthRegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        string normalizedEmail = NormalizeEmail(request.Email);

        bool alreadyExists = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken);

        if (alreadyExists)
        {
            throw new EmailAlreadyInUseException(request.Email);
        }

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = passwordHasher.Hash(request.Password),
            CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime
        };

        dbContext.Users.Add(user);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The unique index is the last line of defence against duplicate registrations.
            throw new EmailAlreadyInUseException(request.Email);
        }

        (string token, DateTime expiresAt) = tokenService.CreateToken(user);

        return new AuthRegisterResponse(user.Id, user.Email, user.DisplayName, token, expiresAt);
    }

    public async Task<AuthLoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        string normalizedEmail = NormalizeEmail(request.Email);

        AppUser? user = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            return null;
        }

        (string token, DateTime expiresAt) = tokenService.CreateToken(user);

        return new AuthLoginResponse(
            token,
            expiresAt,
            new UserResponse(user.Id, user.Email, user.DisplayName));
    }

    private static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();
}
