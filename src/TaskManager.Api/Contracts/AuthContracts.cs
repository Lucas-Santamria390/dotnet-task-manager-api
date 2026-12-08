using System.ComponentModel.DataAnnotations;

namespace TaskManager.Api.Contracts;

public sealed record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required, MinLength(2), MaxLength(100)] string DisplayName);

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(100)] string Password);

public sealed record UserResponse(Guid Id, string Email, string DisplayName);

public sealed record AuthRegisterResponse(
    Guid Id,
    string Email,
    string DisplayName,
    string Token,
    DateTime ExpiresAt);

public sealed record AuthLoginResponse(
    string Token,
    DateTime ExpiresAt,
    UserResponse User);
