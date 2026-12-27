using System.Security.Claims;
using CarolCare.Api.Contracts;
using CarolCare.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarolCare.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService authService) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.RegisterAsync(request, cancellationToken);
        return StatusCode(result.Status, result.Response);
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        return StatusCode(result.Status, result.Response);
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(RefreshRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.RefreshAsync(request.RefreshToken, cancellationToken);
        return StatusCode(result.Status, result.Response);
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(out var userId, out var sessionId))
        {
            return Unauthorized(ApiResponse<MessageData>.Fail(401, "UNAUTHORIZED", "La sesión no es válida."));
        }

        await authService.RevokeSessionAsync(sessionId, userId, cancellationToken);
        return Ok(ApiResponse<MessageData>.Ok(200, new MessageData("Sesión cerrada correctamente")));
    }

    [Authorize]
    [HttpGet("sessions")]
    public async Task<IActionResult> Sessions(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var userId))
        {
            return Unauthorized(ApiResponse<SessionsData>.Fail(401, "UNAUTHORIZED", "La sesión no es válida."));
        }

        var sessions = await authService.GetSessionsAsync(userId, cancellationToken);
        return Ok(ApiResponse<SessionsData>.Ok(200, new SessionsData(sessions)));
    }

    private bool TryGetIdentity(out Guid userId, out Guid sessionId)
    {
        userId = Guid.Empty;
        sessionId = Guid.Empty;
        return Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out userId)
            && Guid.TryParse(User.FindFirstValue("sid"), out sessionId);
    }
}
