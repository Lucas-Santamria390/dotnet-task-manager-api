using System.ComponentModel.DataAnnotations;

namespace TaskManager.Api.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = "TaskManager.Api";

    [Required]
    public string Audience { get; set; } = "TaskManager.Api.Client";

    [Required]
    [MinLength(32)]
    public string Key { get; set; } = string.Empty;

    [Range(1, 1440)]
    public int ExpirationMinutes { get; set; } = 60;
}
