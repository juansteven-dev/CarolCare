using System.Security.Cryptography;
using System.Text;
using CarolCare.Api.Contracts;
using CarolCare.Api.Data;
using CarolCare.Api.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var signingKey = builder.Configuration["Auth:SigningKey"];
var generatedDevelopmentKey = false;
var isLocalEnvironment = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
if (string.IsNullOrWhiteSpace(signingKey))
{
    if (!isLocalEnvironment)
    {
        throw new InvalidOperationException("Configure Auth:SigningKey before starting outside Development.");
    }

    signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    generatedDevelopmentKey = true;
}

var connectionString = builder.Configuration.GetConnectionString("CarolCare")
    ?? (isLocalEnvironment
        ? "Server=localhost\\SQLEXPRESS;Database=CarolCareDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
        : throw new InvalidOperationException("ConnectionStrings:CarolCare is required."));

builder.Services.AddDbContext<CarolCareDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<AuthService>();
builder.Services.AddControllers();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var message = context.ModelState.Values
            .SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage)
            .FirstOrDefault(error => !string.IsNullOrWhiteSpace(error))
            ?? "La solicitud no tiene un formato válido.";
        return new BadRequestObjectResult(ApiResponse<object>.Fail(400, "VALIDATION_ERROR", message));
    };
});
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
    policy.WithOrigins("http://localhost:8443", "http://127.0.0.1:8443", "http://localhost:5173")
        .AllowAnyHeader()
        .AllowAnyMethod()));

builder.Services.Configure<JwtOptions>(options =>
{
    options.SigningKey = signingKey;
    options.Issuer = builder.Configuration["Auth:Issuer"] ?? "CarolCare";
    options.Audience = builder.Configuration["Auth:Audience"] ?? "CarolCare.Frontend";
    options.AccessTokenMinutes = builder.Configuration.GetValue("Auth:AccessTokenMinutes", 15);
    options.RefreshTokenDays = builder.Configuration.GetValue("Auth:RefreshTokenDays", 7);
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Auth:Issuer"] ?? "CarolCare",
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Auth:Audience"] ?? "CarolCare.Frontend",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",
            RoleClaimType = "role",
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var sessionId = context.Principal?.FindFirst("sid")?.Value;
                if (!Guid.TryParse(sessionId, out var id))
                {
                    context.Fail("SESSION_REVOKED");
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<CarolCareDbContext>();
                var active = await db.Sessions.AnyAsync(session =>
                    session.Id == id && session.IsActive && session.ExpiresAt > DateTimeOffset.UtcNow &&
                    session.User.IsActive);
                if (!active) context.Fail("SESSION_REVOKED");
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                var expired = context.AuthenticateFailure is SecurityTokenExpiredException;
                var revoked = context.AuthenticateFailure?.Message.Contains("SESSION_REVOKED", StringComparison.Ordinal) == true;
                var code = revoked ? "SESSION_REVOKED" : expired ? "INVALID_TOKEN" : "UNAUTHORIZED";
                var message = revoked ? "La sesión fue cerrada o revocada." : expired
                    ? "El token de acceso expiró."
                    : "Se requiere una sesión válida.";
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(ApiResponse<object>.Fail(401, code, message));
            },
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ApiAuthorizationMiddlewareResultHandler>();

var app = builder.Build();
if (generatedDevelopmentKey)
{
    app.Logger.LogWarning("Auth:SigningKey is not configured. A temporary development key was generated.");
}

if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<CarolCareDbContext>();
    if (db.Database.IsSqlServer())
    {
        await db.Database.MigrateAsync();
    }

    await DemoInventoryBootstrapper.SeedIfEmptyAsync(db);
    await AdminBootstrapper.ProvisionIfConfiguredAsync(db, builder.Configuration);
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

app.Run();

public partial class Program { }
