namespace CarolCare.Api.Models;

public sealed class InventoryProduct
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Type { get; set; }
    public required string Abc { get; set; }
    public required string Tag { get; set; }
    public required string Code { get; set; }
    public int Qty { get; set; }
    public int Optimal { get; set; }
    public required string Model { get; set; }
    public required string Location { get; set; }
    public int Stage { get; set; }
    public decimal Price { get; set; }
    public required string Supplier { get; set; }
}
