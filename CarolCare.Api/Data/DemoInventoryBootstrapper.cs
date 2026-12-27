using CarolCare.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CarolCare.Api.Data;

public static class DemoInventoryBootstrapper
{
    private static readonly InventoryProduct[] DemoProducts =
    [
        new() { Name = "Guantes de nitrilo", Type = "Suministros", Abc = "A", Tag = "QR", Code = "CC-00124", Qty = 1250, Optimal = 1500, Model = "EOQ", Location = "A - Estante 01", Stage = 1, Price = 18.50m, Supplier = "Medisupply" },
        new() { Name = "Alcohol isopropílico", Type = "Materia prima", Abc = "A", Tag = "RFID", Code = "CC-00218", Qty = 85, Optimal = 400, Model = "EOQ", Location = "B - Estante 02", Stage = 1, Price = 32m, Supplier = "Química Norte" },
        new() { Name = "Kit de curación", Type = "Terminado", Abc = "B", Tag = "QR", Code = "CC-00306", Qty = 640, Optimal = 600, Model = "EOQ", Location = "A - Estante 03", Stage = 2, Price = 42m, Supplier = "Medisupply" },
        new() { Name = "Envases estériles", Type = "En proceso", Abc = "B", Tag = "RFID", Code = "CC-00452", Qty = 1820, Optimal = 1200, Model = "JIT", Location = "C - Estante 01", Stage = 0, Price = 11m, Supplier = "Envases Atlas" },
        new() { Name = "Etiquetas térmicas", Type = "Suministros", Abc = "C", Tag = "QR", Code = "CC-00517", Qty = 2400, Optimal = 2500, Model = "JIT", Location = "C - Estante 02", Stage = 1, Price = 3.20m, Supplier = "Envases Atlas" },
        new() { Name = "Mascarillas quirúrgicas", Type = "Terminado", Abc = "A", Tag = "RFID", Code = "CC-00631", Qty = 3150, Optimal = 3500, Model = "EOQ", Location = "A - Estante 04", Stage = 3, Price = 9m, Supplier = "Medisupply" },
        new() { Name = "Solución salina", Type = "Materia prima", Abc = "B", Tag = "QR", Code = "CC-00712", Qty = 140, Optimal = 500, Model = "EOQ", Location = "B - Estante 04", Stage = 0, Price = 26m, Supplier = "Química Norte" },
        new() { Name = "Rollos de gasa", Type = "En proceso", Abc = "C", Tag = "QR", Code = "CC-00809", Qty = 3000, Optimal = 3200, Model = "JIT", Location = "A - Estante 05", Stage = 2, Price = 12m, Supplier = "Medisupply" },
        new() { Name = "Batas quirúrgicas", Type = "Suministros", Abc = "B", Tag = "QR", Code = "CC-00914", Qty = 980, Optimal = 750, Model = "JIT", Location = "B - Estante 05", Stage = 1, Price = 38m, Supplier = "Medisupply" },
        new() { Name = "Jeringas descartables", Type = "Terminado", Abc = "C", Tag = "RFID", Code = "CC-01026", Qty = 300, Optimal = 800, Model = "EOQ", Location = "C - Estante 03", Stage = 3, Price = 6.50m, Supplier = "Clínica Caribe" },
    ];

    public static async Task<bool> SeedIfEmptyAsync(
        CarolCareDbContext db,
        CancellationToken cancellationToken = default)
    {
        if (await db.Products.AnyAsync(cancellationToken)) return false;

        db.Products.AddRange(DemoProducts.Select(product => new InventoryProduct
        {
            Name = product.Name,
            Type = product.Type,
            Abc = product.Abc,
            Tag = product.Tag,
            Code = product.Code,
            Qty = product.Qty,
            Optimal = product.Optimal,
            Model = product.Model,
            Location = product.Location,
            Stage = product.Stage,
            Price = product.Price,
            Supplier = product.Supplier,
        }));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
