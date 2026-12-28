namespace CandidateRegistration.API.DTOs;

public sealed record LoginRequestDto(string? Username, string? Password);

public sealed record LoginResponseDto(string AccessToken, DateTimeOffset ExpiresAt, string Username);
