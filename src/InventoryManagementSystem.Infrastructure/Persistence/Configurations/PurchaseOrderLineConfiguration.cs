using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using InventoryManagementSystem.Domain.Entities;

namespace InventoryManagementSystem.Infrastructure.Persistence.Configurations;

public class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> builder)
    {
        builder.ToTable("purchase_order_lines", "store");

        builder.HasKey(l => l.PurchaseOrderLineId)
            .HasName("PK_PurchaseOrderLines");

        builder.Property(l => l.OrderNumber)
            .IsRequired();

        builder.Property(l => l.LineNumber)
            .IsRequired();

        builder.Property(l => l.ProductId)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(l => l.ProductDescription)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(l => l.ProductText)
            .HasMaxLength(500);

        builder.Property(l => l.WarehouseCode)
            .HasMaxLength(50)
            .HasDefaultValue("STORE1");

        builder.Property(l => l.UnitOfMeasure)
            .HasMaxLength(20)
            .HasDefaultValue("UN")
            .IsRequired();

        builder.Property(l => l.Quantity)
            .HasColumnType("decimal(18, 2)")
            .IsRequired();

        builder.Property(l => l.DeliveredQuantity)
            .HasColumnType("decimal(18, 2)")
            .HasDefaultValue(0m)
            .IsRequired();

        builder.Property(l => l.UnitPrice)
            .HasColumnType("decimal(18, 2)")
            .IsRequired();

        builder.Property(l => l.CurrencyAmount)
            .HasColumnType("decimal(18, 2)")
            .IsRequired();

        builder.Property(l => l.AccountCode)
            .HasMaxLength(50)
            .HasDefaultValue("41000");

        builder.Property(l => l.TaxCode)
            .HasMaxLength(20)
            .HasDefaultValue("0");

        builder.Property(l => l.LineStatus)
            .HasMaxLength(10)
            .HasDefaultValue("O")
            .IsRequired();

        builder.Property(l => l.DeliveryDate)
            .HasColumnType("datetime2");

        builder.HasIndex(l => new { l.OrderNumber, l.LineNumber })
            .IsUnique()
            .HasDatabaseName("IX_PurchaseOrderLines_OrderNumber_LineNumber");

        builder.HasOne(l => l.PurchaseOrder)
            .WithMany(po => po.Lines)
            .HasForeignKey(l => l.OrderNumber)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_PurchaseOrderLines_Orders");

        builder.HasOne(l => l.Product)
            .WithMany(p => p.PurchaseOrderLines)
            .HasForeignKey(l => l.ProductId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("FK_PurchaseOrderLines_Products");
    }
}
