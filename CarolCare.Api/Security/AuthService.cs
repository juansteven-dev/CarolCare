using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CarolCare.Api.Contracts;
using CarolCare.Api.Data;
using CarolCare.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;

namespace CarolCare.Api.Security;

public sealed class AuthService(
    CarolCareDbContext db,
    IOptions<JwtOptions> jwtOptions,
    ILogger<AuthService> logger)
{
    private const string OperatorRole = "OPERATOR";
    private readonly PasswordHasher<UserAccount> passwordHasher = new();

    public async Task<(int Status, ApiResponse<RegisterData> Response)> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrEmpty(request.Password))
        {
            return (400, ApiResponse<RegisterData>.Fail(400, "VALIDATION_ERROR",
                "Nombre, correo y contraseña son obligatorios."));
        }

        var name = request.Name.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        if (name.Length is < 2 or > 120 || !IsValidEmail(email) || request.Password.Length is < 8 or > 128)
        {
            return (400, ApiResponse<RegisterData>.Fail(400, "VALIDATION_ERROR",
                "Nombre, correo o contraseña no cumplen los requisitos."));
        }

        if (request.Role is not null && !string.Equals(request.Role, OperatorRole, StringComparison.Ordinal))
        {
            return (400, ApiResponse<RegisterData>.Fail(400, "INVALID_ROLE",
                "El registro público solo permite crear usuarios con rol OPERATOR."));
        }

        if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
        {
            return (409, ApiResponse<RegisterData>.Fail(409, "EMAIL_ALREADY_EXISTS",
                "Ya existe una cuenta con ese correo."));
        }

        var user = new UserAccount
        {
            Name = name,
            Email = email,
            Role = OperatorRole,
            PasswordHash = "pending",
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            if (exception.GetBaseException() is SqlException { Number: 2601 or 2627 })
            {
                return (409, ApiResponse<RegisterData>.Fail(409, "EMAIL_ALREADY_EXISTS",
                    "Ya existe una cuenta con ese correo."));
            }

            logger.LogError(exception, "Unable to persist a new user account.");
            return (500, ApiResponse<RegisterData>.Fail(500, "DATABASE_ERROR",
                "No fue posible guardar la cuenta."));
        }

        return (201, ApiResponse<RegisterData>.Ok(201, new RegisterData(ToUserResponse(user))));
    }

    public async Task<(int Status, ApiResponse<LoginData> Response)> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            return (401, ApiResponse<LoginData>.Fail(401, "INVALID_CREDENTIALS",
                "El correo o la contraseña no son válidos."));
        }

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(item => item.Email == email, cancellationToken);
        if (user is null || !user.IsActive ||
            passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            return (401, ApiResponse<LoginData>.Fail(401, "INVALID_CREDENTIALS",
                "El correo o la contraseña no son válidos."));
        }

        return (200, ApiResponse<LoginData>.Ok(200,
            await CreateSessionAsync(user, cancellationToken)));
    }

    public async Task<(int Status, ApiResponse<RefreshData> Response)> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return (401, ApiResponse<RefreshData>.Fail(401, "INVALID_TOKEN", "El token de renovación no es válido."));
        }

        var tokenHash = HashToken(refreshToken);
        var session = await db.Sessions.Include(item => item.User)
            .SingleOrDefaultAsync(item => item.RefreshTokenHash == tokenHash, cancellationToken);
        if (session is null || !session.IsActive || !session.User.IsActive || session.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            return (401, ApiResponse<RefreshData>.Fail(401, "SESSION_INACTIVE", "La sesión expiró o fue revocada."));
        }

        var newRefreshToken = CreateRefreshToken();
        session.RefreshTokenHash = HashToken(newRefreshToken);
        session.ExpiresAt = DateTimeOffset.UtcNow.AddDays(jwtOptions.Value.RefreshTokenDays);
        await db.SaveChangesAsync(cancellationToken);
        var accessToken = CreateAccessToken(session.User, session.Id);
        return (200, ApiResponse<RefreshData>.Ok(200,
            new RefreshData(accessToken, newRefreshToken, session.Id.ToString())));
    }

    public async Task<IReadOnlyList<AuthSessionResponse>> GetSessionsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var sessions = await db.Sessions.AsNoTracking()
            .Where(session => session.UserId == userId)
            .OrderByDescending(session => session.CreatedAt)
            .ToListAsync(cancellationToken);

        // Se convierte en memoria: SQL Server devuelve los GUID en mayúsculas y el login en minúsculas.
        return sessions.Select(session => new AuthSessionResponse(
            session.Id.ToString(), session.UserId.ToString(), session.IsActive,
            session.ExpiresAt, session.CreatedAt)).ToList();
    }

    public async Task<bool> RevokeSessionAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken)
    {
        var session = await db.Sessions.SingleOrDefaultAsync(
            item => item.Id == sessionId && item.UserId == userId, cancellationToken);
        if (session is null) return false;
        session.IsActive = false;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<LoginData> CreateSessionAsync(UserAccount user, CancellationToken cancellationToken)
    {
        var refreshToken = CreateRefreshToken();
        var session = new AuthSession
        {
            UserId = user.Id,
            User = user,
            RefreshTokenHash = HashToken(refreshToken),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(jwtOptions.Value.RefreshTokenDays),
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return new LoginData(CreateAccessToken(user, session.Id), refreshToken,
            session.Id.ToString(), ToUserResponse(user));
    }

    private string CreateAccessToken(UserAccount user, Guid sessionId)
    {
        var now = DateTime.UtcNow;
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim("name", user.Name),
            new Claim("role", user.Role),
            new Claim("sid", sessionId.ToString()),
        };
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Value.SigningKey)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: jwtOptions.Value.Issuer,
            audience: jwtOptions.Value.Audience,
            claims: claims,
            notBefore: now,
            expires: now.AddMinutes(jwtOptions.Value.AccessTokenMinutes),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static AuthUserResponse ToUserResponse(UserAccount user) =>
        new(user.Id.ToString(), user.Name, user.Email, user.Role, user.IsActive, user.CreatedAt);

    private static string CreateRefreshToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(48))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static bool IsValidEmail(string email) =>
        email.Length <= 255 && System.Net.Mail.MailAddress.TryCreate(email, out var address) && address.Address == email;
}
