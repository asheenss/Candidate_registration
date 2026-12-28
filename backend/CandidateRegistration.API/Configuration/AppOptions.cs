namespace CandidateRegistration.API.Configuration;

public sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>Relative paths are resolved against the content root.</summary>
    public string DataDirectory { get; set; } = "App_Data";
    public int MaxResumeSizeMb { get; set; } = 5;
    public int MaxPhotoSizeMb { get; set; } = 2;
}

public sealed class AdminOptions
{
    public const string Section = "Admin";

    public string Username { get; set; } = "admin";

    /// <summary>Set with "dotnet run -- set-admin-password". Never store it in appsettings.json.</summary>
    public string? PasswordHash { get; set; }
}

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "CandidateRegistration.API";
    public string Audience { get; set; } = "candidate-portal-ui";
    public int ExpiryMinutes { get; set; } = 60;

    /// <summary>At least 32 characters. When empty, a random key is generated each time the API starts.</summary>
    public string? SigningKey { get; set; }
}

public sealed class RateLimitOptions
{
    public const string Section = "RateLimiting";

    public int RegistrationsPerMinute { get; set; } = 10;
    public int LoginsPerMinute { get; set; } = 5;
}
