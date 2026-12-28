using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CandidateRegistration.API.Configuration;
using CandidateRegistration.API.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CandidateRegistration.API.Services;

public interface IAuthService
{
    /// <summary>False until an administrator password has been set.</summary>
    bool IsConfigured { get; }

    /// <returns>Null when the user name or password is wrong.</returns>
    LoginResponseDto? Login(LoginRequestDto request);
}

/// <summary>Signs in the single administrator account defined in configuration.</summary>
public sealed class AuthService(
    IOptions<AdminOptions> adminOptions,
    IOptions<JwtOptions> jwtOptions,
    JwtSigningKey signingKey,
    TimeProvider timeProvider) : IAuthService
{
    public const string AdminRole = "Administrator";

    private static readonly PasswordHasher<AdminOptions> Hasher = new();

    public bool IsConfigured => !string.IsNullOrWhiteSpace(adminOptions.Value.PasswordHash);

    public static string HashPassword(string password) => Hasher.HashPassword(new AdminOptions(), password);

    public LoginResponseDto? Login(LoginRequestDto request)
    {
        var admin = adminOptions.Value;

        // Always check the password, so response time does not reveal whether the user name was right.
        var passwordMatches = Hasher.VerifyHashedPassword(admin, admin.PasswordHash!, request.Password ?? string.Empty)
            != PasswordVerificationResult.Failed;
        var usernameMatches = string.Equals(request.Username?.Trim(), admin.Username, StringComparison.OrdinalIgnoreCase);
        if (!passwordMatches || !usernameMatches)
        {
            return null;
        }

        var jwt = jwtOptions.Value;
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(jwt.ExpiryMinutes);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity([new Claim("name", admin.Username), new Claim("role", AdminRole)]),
            SigningCredentials = new SigningCredentials(signingKey.Key, SecurityAlgorithms.HmacSha256),
        });

        return new LoginResponseDto(token, expiresAt, admin.Username);
    }
}

/// <summary>The key that signs access tokens: the configured one, or a random one for this run.</summary>
public sealed class JwtSigningKey
{
    private const int MinimumLength = 32;

    public JwtSigningKey(IOptions<JwtOptions> options)
    {
        var configured = options.Value.SigningKey;
        if (configured is { Length: > 0 and < MinimumLength })
        {
            throw new InvalidOperationException($"Jwt:SigningKey must be at least {MinimumLength} characters long.");
        }

        IsTemporary = string.IsNullOrEmpty(configured);
        Key = new SymmetricSecurityKey(
            IsTemporary ? RandomNumberGenerator.GetBytes(64) : Encoding.UTF8.GetBytes(configured!));
    }

    public SymmetricSecurityKey Key { get; }

    public bool IsTemporary { get; }
}
