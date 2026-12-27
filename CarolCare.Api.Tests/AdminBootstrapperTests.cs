using CarolCare.Api.Data;
using CarolCare.Api.Models;
using CarolCare.Api.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CarolCare.Api.Tests;

public sealed class AdminBootstrapperTests
{
    [Fact]
    public async Task Configured_bootstrap_creates_one_admin_with_a_hashed_password()
    {
        await using var db = CreateDatabase();
        var configuration = Configuration(
            ("Auth:BootstrapAdmin:Name", " Ana Morales "),
            ("Auth:BootstrapAdmin:Email", "ANA@example.com "),
            ("Auth:BootstrapAdmin:Password", "StrongPass123!"));

        Assert.True(await AdminBootstrapper.ProvisionIfConfiguredAsync(db, configuration));
        Assert.False(await AdminBootstrapper.ProvisionIfConfiguredAsync(db, configuration));

        var admin = await db.Users.SingleAsync();
        Assert.Equal("Ana Morales", admin.Name);
        Assert.Equal("ana@example.com", admin.Email);
        Assert.Equal("ADMIN", admin.Role);
        Assert.NotEqual("StrongPass123!", admin.PasswordHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<UserAccount>().VerifyHashedPassword(admin, admin.PasswordHash, "StrongPass123!"));
    }

    [Fact]
    public async Task Bootstrap_without_configuration_does_not_create_an_account()
    {
        await using var db = CreateDatabase();

        Assert.False(await AdminBootstrapper.ProvisionIfConfiguredAsync(
            db, Configuration(Array.Empty<KeyValuePair<string, string?>>())));
        Assert.Empty(await db.Users.ToListAsync());
    }

    [Fact]
    public async Task Bootstrap_does_not_promote_an_existing_operator()
    {
        await using var db = CreateDatabase();
        db.Users.Add(new UserAccount
        {
            Name = "Ana Operadora",
            Email = "ana@example.com",
            Role = "OPERATOR",
            PasswordHash = "existing-hash",
        });
        await db.SaveChangesAsync();
        var configuration = Configuration(
            ("Auth:BootstrapAdmin:Name", "Ana Morales"),
            ("Auth:BootstrapAdmin:Email", "ana@example.com"),
            ("Auth:BootstrapAdmin:Password", "StrongPass123!"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => AdminBootstrapper.ProvisionIfConfiguredAsync(db, configuration));
        Assert.Equal("OPERATOR", (await db.Users.SingleAsync()).Role);
    }

    private static CarolCareDbContext CreateDatabase() =>
        new(new DbContextOptionsBuilder<CarolCareDbContext>()
            .UseInMemoryDatabase($"AdminBootstrapTests-{Guid.NewGuid()}")
            .Options);

    private static IConfiguration Configuration(params (string Key, string? Value)[] values) =>
        Configuration(values.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value)));

    private static IConfiguration Configuration(IEnumerable<KeyValuePair<string, string?>> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
