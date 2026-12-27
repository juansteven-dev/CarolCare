namespace CarolCare.Api.Contracts;

public sealed record RegisterRequest(string Name, string Email, string Password, string? Role = null);
public sealed record LoginRequest(string Email, string Password);
public sealed record RefreshRequest(string RefreshToken);

public sealed record AuthUserResponse(
    string Id,
    string Name,
    string Email,
    string Role,
    bool IsActive,
    DateTimeOffset CreatedAt);

public sealed record AuthSessionResponse(
    string Id,
    string UserId,
    bool IsActive,
    DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt);

public sealed record LoginData(
    string AccessToken,
    string RefreshToken,
    string SessionId,
    AuthUserResponse User);

public sealed record RefreshData(string AccessToken, string RefreshToken, string SessionId);
public sealed record RegisterData(AuthUserResponse User);
public sealed record SessionsData(IReadOnlyList<AuthSessionResponse> Sessions);
public sealed record MessageData(string Message);
