namespace CarolCare.Api.Contracts;

public sealed record ProductRequest(
    string Name,
    string Type,
    string Abc,
    string Tag,
    string Code,
    int Qty,
    int Optimal,
    string Model,
    string Location,
    int Stage,
    decimal Price,
    string? Supplier);

public sealed record ProductsData(IReadOnlyList<Models.InventoryProduct> Products);
public sealed record ProductData(Models.InventoryProduct Product);
