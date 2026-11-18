using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using InventoryManagementSystem.Domain.Entities;

namespace InventoryManagementSystem.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", "store");

        builder.HasKey(p => p.ProductId);
        builder.Property(p => p.ProductId)
            .HasColumnName("ProductID")
            .HasMaxLength(50)
            .ValueGeneratedNever();

        builder.Property(p => p.CategoryId)
            .HasColumnName("CategoryID")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(p => p.ProductName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(p => p.Description)
            .HasMaxLength(255);

        builder.Property(p => p.Price)
            .HasColumnType("decimal(10, 2)")
            .IsRequired();

        builder.Property(p => p.StockQuantity)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(p => p.ReservedQuantity)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(p => p.UnitOfMeasure)
            .HasMaxLength(20);

        builder.Property(p => p.WarehouseCode)
            .HasMaxLength(50);

        builder.Property(p => p.IsStocked)
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(p => p.ReorderLevel)
            .HasDefaultValue(10)
            .IsRequired();

        builder.Property(p => p.TargetStockLevel)
            .HasDefaultValue(50)
            .IsRequired();

        builder.Property(p => p.IsActive)
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(p => p.LastSyncedAtUtc)
            .HasColumnType("datetime2");

        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("FK_Products_Categories");

        builder.Property(p => p.SupplierId)
            .HasColumnName("SupplierId")
            .HasMaxLength(50);

        builder.HasOne(p => p.Supplier)
            .WithMany(s => s.Products)
            .HasForeignKey(p => p.SupplierId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("FK_Products_Suppliers");
    }
}
