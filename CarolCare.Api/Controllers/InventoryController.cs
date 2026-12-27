using CarolCare.Api.Contracts;
using CarolCare.Api.Data;
using CarolCare.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CarolCare.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/inventory")]
public sealed class InventoryController(CarolCareDbContext db, ILogger<InventoryController> logger) : ControllerBase
{
    private static readonly HashSet<string> ProductTypes = new(StringComparer.Ordinal)
    {
        "Materia prima", "En proceso", "Terminado", "Suministros",
    };

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var products = await db.Products.AsNoTracking().OrderBy(product => product.Id).ToListAsync(cancellationToken);
        return Ok(ApiResponse<ProductsData>.Ok(200, new ProductsData(products)));
    }

    [Authorize(Roles = "ADMIN,WAREHOUSE_MANAGER")]
    [HttpPost]
    public async Task<IActionResult> Create(ProductRequest request, CancellationToken cancellationToken)
    {
        var validationError = Validate(request);
        if (validationError is not null) return ValidationFailure(validationError);

        var code = request.Code.Trim();
        if (await db.Products.AnyAsync(product => product.Code == code, cancellationToken))
        {
            return DuplicateCode();
        }

        var product = ToProduct(request, code);
        db.Products.Add(product);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            return DuplicateCode();
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "Unable to create inventory product.");
            return StatusCode(500, ApiResponse<object>.Fail(500, "DATABASE_ERROR", "No fue posible guardar el producto."));
        }

        return StatusCode(201, ApiResponse<ProductData>.Ok(201, new ProductData(product)));
    }

    [Authorize(Roles = "ADMIN,WAREHOUSE_MANAGER")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id, ProductRequest request, CancellationToken cancellationToken)
    {
        var validationError = Validate(request);
        if (validationError is not null) return ValidationFailure(validationError);

        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (product is null) return NotFoundProduct();

        var code = request.Code.Trim();
        var duplicate = await db.Products.AnyAsync(item => item.Id != id && item.Code == code, cancellationToken);
        if (duplicate) return DuplicateCode();

        CopyToProduct(product, request, code);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            return DuplicateCode();
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "Unable to update inventory product {ProductId}.", id);
            return StatusCode(500, ApiResponse<object>.Fail(500, "DATABASE_ERROR", "No fue posible actualizar el producto."));
        }

        return Ok(ApiResponse<ProductData>.Ok(200, new ProductData(product)));
    }

    [Authorize(Roles = "ADMIN,WAREHOUSE_MANAGER")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (product is null) return NotFoundProduct();

        db.Products.Remove(product);
        await db.SaveChangesAsync(cancellationToken);
        return Ok(ApiResponse<MessageData>.Ok(200, new MessageData("Producto eliminado correctamente.")));
    }

    private static string? Validate(ProductRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 160)
            return "El nombre del producto es obligatorio y no puede superar 160 caracteres.";
        if (!ProductTypes.Contains(request.Type)) return "El tipo de producto no es válido.";
        if (request.Abc is not ("A" or "B" or "C")) return "La clasificación ABC no es válida.";
        if (request.Tag is not ("QR" or "RFID")) return "La etiqueta debe ser QR o RFID.";
        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Trim().Length > 100)
            return "El código de etiqueta es obligatorio y no puede superar 100 caracteres.";
        if (request.Qty < 0) return "La cantidad no puede ser negativa.";
        if (request.Optimal < 1) return "El punto óptimo debe ser al menos 1.";
        if (request.Model is not ("EOQ" or "JIT")) return "El modelo de reposición no es válido.";
        if (string.IsNullOrWhiteSpace(request.Location) || request.Location.Trim().Length > 120)
            return "La ubicación es obligatoria y no puede superar 120 caracteres.";
        if (request.Stage is < 0 or > 3) return "La etapa debe estar entre 0 y 3.";
        if (request.Price < 0) return "El precio no puede ser negativo.";
        if (request.Supplier?.Trim().Length > 160) return "El proveedor no puede superar 160 caracteres.";
        return null;
    }

    private static InventoryProduct ToProduct(ProductRequest request, string code) => new()
    {
        Name = request.Name.Trim(),
        Type = request.Type,
        Abc = request.Abc,
        Tag = request.Tag,
        Code = code,
        Qty = request.Qty,
        Optimal = request.Optimal,
        Model = request.Model,
        Location = request.Location.Trim(),
        Stage = request.Stage,
        Price = request.Price,
        Supplier = request.Supplier?.Trim() ?? string.Empty,
    };

    private static void CopyToProduct(InventoryProduct product, ProductRequest request, string code)
    {
        product.Name = request.Name.Trim();
        product.Type = request.Type;
        product.Abc = request.Abc;
        product.Tag = request.Tag;
        product.Code = code;
        product.Qty = request.Qty;
        product.Optimal = request.Optimal;
        product.Model = request.Model;
        product.Location = request.Location.Trim();
        product.Stage = request.Stage;
        product.Price = request.Price;
        product.Supplier = request.Supplier?.Trim() ?? string.Empty;
    }

    private BadRequestObjectResult ValidationFailure(string message) =>
        BadRequest(ApiResponse<object>.Fail(400, "VALIDATION_ERROR", message));

    private ConflictObjectResult DuplicateCode() =>
        Conflict(ApiResponse<object>.Fail(409, "DUPLICATE_PRODUCT_CODE", "Ya existe un producto con ese código."));

    private NotFoundObjectResult NotFoundProduct() =>
        NotFound(ApiResponse<object>.Fail(404, "PRODUCT_NOT_FOUND", "No se encontró el producto."));
}
