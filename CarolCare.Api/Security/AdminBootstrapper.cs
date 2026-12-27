using CarolCare.Api.Data;
using CarolCare.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CarolCare.Api.Security;

public static class AdminBootstrapper
{
    private const string AdminRole = "ADMIN";
    private const string ConfigPrefix = "Auth:BootstrapAdmin:";

    public static async Task<bool> ProvisionIfConfiguredAsync(
        CarolCareDbContext db,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        var configuredName = configuration[$"{ConfigPrefix}Name"];
        var configuredEmail = configuration[$"{ConfigPrefix}Email"];
        var configuredPassword = configuration[$"{ConfigPrefix}Password"];
        if (configuredName is null && configuredEmail is null && configuredPassword is null)
            return false;

        if (await db.Users.AnyAsync(user => user.Role == AdminRole, cancellationToken))
            return false;

        if (string.IsNullOrWhiteSpace(configuredName) ||
            string.IsNullOrWhiteSpace(configuredEmail) ||
            string.IsNullOrEmpty(configuredPassword))
        {
            throw new InvalidOperationException(
                "Auth:BootstrapAdmin requires Name, Email, and Password when configured.");
        }

        var name = configuredName.Trim();
        var email = configuredEmail.Trim().ToLowerInvariant();
        if (name.Length is < 2 or > 120 || !IsValidEmail(email) || configuredPassword.Length is < 8 or > 128)
        {
            throw new InvalidOperationException(
                "Auth:BootstrapAdmin values do not meet the account requirements.");
        }

        if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
        {
            throw new InvalidOperationException(
                "The bootstrap email already belongs to a non-administrator account.");
        }

        var admin = new UserAccount
        {
            Name = name,
            Email = email,
            Role = AdminRole,
            PasswordHash = "pending",
        };
        admin.PasswordHash = new PasswordHasher<UserAccount>().HashPassword(admin, configuredPassword);
        db.Users.Add(admin);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static bool IsValidEmail(string email) =>
        email.Length <= 255 &&
        System.Net.Mail.MailAddress.TryCreate(email, out var address) &&
        address.Address == email;
}
