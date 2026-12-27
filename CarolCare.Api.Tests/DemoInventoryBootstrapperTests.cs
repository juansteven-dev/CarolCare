using CarolCare.Api.Data;
using CarolCare.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CarolCare.Api.Tests;

public sealed class DemoInventoryBootstrapperTests
{
    [Fact]
    public async Task Seeds_ten_products_when_inventory_is_empty_and_is_idempotent()
    {
        await using var db = CreateDatabase();

        Assert.True(await DemoInventoryBootstrapper.SeedIfEmptyAsync(db));
        Assert.False(await DemoInventoryBootstrapper.SeedIfEmptyAsync(db));

        var products = await db.Products.ToListAsync();
        Assert.Equal(10, products.Count);
        Assert.Equal(10, products.Select(product => product.Code).Distinct().Count());
        Assert.Contains(products, product => product.Qty < product.Optimal * 0.6);
        Assert.Contains(products, product => product.Model == "EOQ");
        Assert.Contains(products, product => product.Model == "JIT");
        Assert.Equal(4, products.Select(product => product.Supplier).Distinct().Count());
        Assert.Equal(4, products.Select(product => product.Stage).Distinct().Count());
    }

    [Fact]
    public async Task Does_not_add_demo_products_to_a_populated_inventory()
    {
        await using var db = CreateDatabase();
        db.Products.Add(new InventoryProduct
        {
            Name = "Producto existente",
            Type = "Suministros",
            Abc = "A",
            Tag = "QR",
            Code = "CC-EXISTING",
            Qty = 1,
            Optimal = 1,
            Model = "EOQ",
            Location = "A - Estante 01",
            Stage = 0,
            Price = 1m,
            Supplier = "Proveedor existente",
        });
        await db.SaveChangesAsync();

        Assert.False(await DemoInventoryBootstrapper.SeedIfEmptyAsync(db));
        Assert.Single(await db.Products.ToListAsync());
    }

    private static CarolCareDbContext CreateDatabase() =>
        new(new DbContextOptionsBuilder<CarolCareDbContext>()
            .UseInMemoryDatabase($"DemoInventoryBootstrapper-{Guid.NewGuid()}")
            .Options);
}
