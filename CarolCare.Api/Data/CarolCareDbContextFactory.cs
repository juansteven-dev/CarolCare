using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CarolCare.Api.Data;

public sealed class CarolCareDbContextFactory : IDesignTimeDbContextFactory<CarolCareDbContext>
{
    public CarolCareDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__CarolCare")
            ?? "Server=localhost\\SQLEXPRESS;Database=CarolCareAuthDev;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";
        var options = new DbContextOptionsBuilder<CarolCareDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        return new CarolCareDbContext(options);
    }
}
