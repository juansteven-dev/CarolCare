using CarolCare.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CarolCare.Api.Data;

public sealed class CarolCareDbContext(DbContextOptions<CarolCareDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<AuthSession> Sessions => Set<AuthSession>();
    public DbSet<InventoryProduct> Products => Set<InventoryProduct>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Name).HasMaxLength(120).IsRequired();
            entity.Property(user => user.Email).HasMaxLength(255).IsRequired();
            entity.HasIndex(user => user.Email).IsUnique();
            entity.Property(user => user.Role).HasMaxLength(32).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired();
        });

        modelBuilder.Entity<AuthSession>(entity =>
        {
            entity.HasKey(session => session.Id);
            entity.Property(session => session.RefreshTokenHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(session => session.RefreshTokenHash).IsUnique();
            entity.HasOne(session => session.User)
                .WithMany(user => user.Sessions)
                .HasForeignKey(session => session.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InventoryProduct>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Name).HasMaxLength(160).IsRequired();
            entity.Property(product => product.Type).HasMaxLength(40).IsRequired();
            entity.Property(product => product.Abc).HasMaxLength(1).IsRequired();
            entity.Property(product => product.Tag).HasMaxLength(8).IsRequired();
            entity.Property(product => product.Code).HasMaxLength(100).IsRequired();
            entity.HasIndex(product => product.Code).IsUnique();
            entity.Property(product => product.Model).HasMaxLength(8).IsRequired();
            entity.Property(product => product.Location).HasMaxLength(120).IsRequired();
            entity.Property(product => product.Price).HasPrecision(18, 2);
            entity.Property(product => product.Supplier).HasMaxLength(160).IsRequired();
        });
    }
}
