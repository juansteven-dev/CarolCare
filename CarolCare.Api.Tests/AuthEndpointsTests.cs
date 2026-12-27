using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CarolCare.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CarolCare.Api.Tests;

public sealed class AuthEndpointsTests
{
    [Fact]
    public async Task Registration_login_refresh_logout_and_sessions_follow_contract()
    {
        using var factory = new AuthApiFactory();
        using var client = factory.CreateClient();

        var registration = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Ana Morales",
            email = "ana@example.com",
            password = "StrongPass123!",
        });

        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using var registrationJson = JsonDocument.Parse(await registration.Content.ReadAsStringAsync());
        Assert.True(registrationJson.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("OPERATOR", registrationJson.RootElement.GetProperty("data")
            .GetProperty("user").GetProperty("role").GetString());

        var invalidLogin = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "ana@example.com",
            password = "wrong-password",
        });
        Assert.Equal(HttpStatusCode.Unauthorized, invalidLogin.StatusCode);
        using var invalidJson = JsonDocument.Parse(await invalidLogin.Content.ReadAsStringAsync());
        Assert.Equal("INVALID_CREDENTIALS", invalidJson.RootElement.GetProperty("error").GetProperty("code").GetString());

        var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "ana@example.com",
            password = "StrongPass123!",
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var loginJson = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var loginData = loginJson.RootElement.GetProperty("data");
        var accessToken = loginData.GetProperty("accessToken").GetString()!;
        var refreshToken = loginData.GetProperty("refreshToken").GetString()!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var sessions = await client.GetFromJsonAsync<JsonElement>("/api/auth/sessions");
        Assert.True(sessions.GetProperty("success").GetBoolean());
        var currentSession = Assert.Single(sessions.GetProperty("data").GetProperty("sessions").EnumerateArray());
        Assert.Equal(loginData.GetProperty("sessionId").GetString(), currentSession.GetProperty("id").GetString());

        var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        using var refreshJson = JsonDocument.Parse(await refresh.Content.ReadAsStringAsync());
        var newAccessToken = refreshJson.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", newAccessToken);
        var logout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);

        var revokedRequest = await client.GetAsync("/api/auth/sessions");
        Assert.Equal(HttpStatusCode.Unauthorized, revokedRequest.StatusCode);
        using var revokedJson = JsonDocument.Parse(await revokedRequest.Content.ReadAsStringAsync());
        Assert.Equal("SESSION_REVOKED", revokedJson.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Registration_rejects_privileged_roles_and_duplicate_email()
    {
        using var factory = new AuthApiFactory();
        using var client = factory.CreateClient();
        var elevated = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Ana Morales",
            email = "ana@example.com",
            password = "StrongPass123!",
            role = "ADMIN",
        });
        Assert.Equal(HttpStatusCode.BadRequest, elevated.StatusCode);

        var first = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Ana Morales",
            email = "ana@example.com",
            password = "StrongPass123!",
        });
        var duplicate = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Ana Morales",
            email = "ana@example.com",
            password = "StrongPass123!",
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Protected_sessions_endpoint_returns_standard_unauthorized_response()
    {
        using var factory = new AuthApiFactory();
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/auth/sessions");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(json.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("UNAUTHORIZED", json.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Invalid_request_body_uses_the_standard_response_envelope()
    {
        using var factory = new AuthApiFactory();
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "A",
            email = "not-an-email",
            password = "short",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, json.RootElement.GetProperty("status").GetInt32());
        Assert.False(json.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("VALIDATION_ERROR", json.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    private sealed class AuthApiFactory : WebApplicationFactory<Program>
    {
        private readonly string databaseName = $"CarolCareTests-{Guid.NewGuid()}";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Auth:SigningKey"] = "test-signing-key-that-is-long-enough-for-hmac-sha256",
                    ["ConnectionStrings:CarolCare"] = "Server=(local);Database=not-used;Trusted_Connection=True;",
                }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<CarolCareDbContext>();
                services.RemoveAll<DbContextOptions<CarolCareDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<CarolCareDbContext>>();
                services.AddDbContext<CarolCareDbContext>(options =>
                    options.UseInMemoryDatabase(databaseName));
            });
        }
    }
}
