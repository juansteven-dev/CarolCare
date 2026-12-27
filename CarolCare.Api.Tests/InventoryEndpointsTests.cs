using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CarolCare.Api.Data;
using CarolCare.Api.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CarolCare.Api.Tests;

public sealed class InventoryEndpointsTests
{
    [Fact]
    public async Task Admin_can_create_read_update_and_delete_products()
    {
        using var factory = new InventoryApiFactory();
        using var client = await factory.CreateAdminClientAsync();

        var created = await client.PostAsJsonAsync("/api/inventory", ProductRequest());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var createdProduct = createdJson.RootElement.GetProperty("data").GetProperty("product");
        var id = createdProduct.GetProperty("id").GetInt32();
        Assert.Equal("Guantes de nitrilo", createdProduct.GetProperty("name").GetString());

        var listed = await client.GetFromJsonAsync<JsonElement>("/api/inventory");
        Assert.Single(listed.GetProperty("data").GetProperty("products").EnumerateArray());

        var updated = await client.PatchAsJsonAsync($"/api/inventory/{id}", ProductRequest(qty: 900, price: 20.25m));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        var updatedProduct = updatedJson.RootElement.GetProperty("data").GetProperty("product");
        Assert.Equal(900, updatedProduct.GetProperty("qty").GetInt32());
        Assert.Equal(20.25m, updatedProduct.GetProperty("price").GetDecimal());

        var deleted = await client.DeleteAsync($"/api/inventory/{id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        var emptyList = await client.GetFromJsonAsync<JsonElement>("/api/inventory");
        Assert.Empty(emptyList.GetProperty("data").GetProperty("products").EnumerateArray());
    }

    [Fact]
    public async Task Operator_can_read_but_cannot_write_and_invalid_stock_is_rejected()
    {
        using var factory = new InventoryApiFactory();
        using var client = factory.CreateClient();
        var registration = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Olga Operadora",
            email = "olga@example.com",
            password = "StrongPass123!",
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "olga@example.com",
            password = "StrongPass123!",
        });
        using var loginJson = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var accessToken = loginJson.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var listed = await client.GetAsync("/api/inventory");
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);

        var forbidden = await client.PostAsJsonAsync("/api/inventory", ProductRequest());
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var forbiddenJson = JsonDocument.Parse(await forbidden.Content.ReadAsStringAsync());
        Assert.Equal("FORBIDDEN", forbiddenJson.RootElement.GetProperty("error").GetProperty("code").GetString());

        using var adminClient = await factory.CreateAdminClientAsync();
        var invalid = await adminClient.PostAsJsonAsync("/api/inventory", ProductRequest(qty: -1));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var invalidJson = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        Assert.Equal("VALIDATION_ERROR", invalidJson.RootElement.GetProperty("error").GetProperty("code").GetString());

        var created = await adminClient.PostAsJsonAsync("/api/inventory", ProductRequest());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var duplicate = await adminClient.PostAsJsonAsync("/api/inventory", ProductRequest());
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    private static object ProductRequest(int qty = 1250, decimal price = 18.50m) => new
    {
        name = "Guantes de nitrilo",
        type = "Suministros",
        abc = "A",
        tag = "QR",
        code = "CC-00124",
        qty,
        optimal = 1500,
        model = "EOQ",
        location = "A · Estante 01",
        stage = 1,
        price,
        supplier = "Medisupply",
    };

    private sealed class InventoryApiFactory : WebApplicationFactory<Program>
    {
        private readonly string databaseName = $"CarolCareInventoryTests-{Guid.NewGuid()}";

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
                services.AddDbContext<CarolCareDbContext>(options => options.UseInMemoryDatabase(databaseName));
            });
        }

        public async Task<HttpClient> CreateAdminClientAsync()
        {
            var client = CreateClient();
            using (var scope = Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<CarolCareDbContext>();
                var admin = new UserAccount
                {
                    Name = "Ana Admin",
                    Email = "admin@example.com",
                    Role = "ADMIN",
                    PasswordHash = "pending",
                };
                admin.PasswordHash = new PasswordHasher<UserAccount>().HashPassword(admin, "AdminPass123!");
                db.Users.Add(admin);
                await db.SaveChangesAsync();
            }

            var login = await client.PostAsJsonAsync("/api/auth/login", new
            {
                email = "admin@example.com",
                password = "AdminPass123!",
            });
            login.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            var accessToken = json.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return client;
        }
    }
}
