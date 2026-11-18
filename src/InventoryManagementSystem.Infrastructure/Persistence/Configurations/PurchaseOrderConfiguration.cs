using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using InventoryManagementSystem.Domain.Entities;

namespace InventoryManagementSystem.Infrastructure.Persistence.Configurations;

public class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
    {
        builder.ToTable("purchase_orders", "store");

        builder.HasKey(po => po.OrderNumber)
            .HasName("PK_PurchaseOrders");

        builder.Property(po => po.OrderNumber)
            .ValueGeneratedNever();

        builder.Property(po => po.CompanyId)
            .HasMaxLength(20)
            .HasDefaultValue("GG")
            .IsRequired();

        builder.Property(po => po.SupplierId)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(po => po.OrderDate)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(po => po.DeliveryDate)
            .HasColumnType("datetime2");

        builder.Property(po => po.OrderStatus)
            .HasMaxLength(10)
            .HasDefaultValue("O")
            .IsRequired();

        builder.Property(po => po.OrderType)
            .HasMaxLength(10)
            .HasDefaultValue("10")
            .IsRequired();

        builder.Property(po => po.CurrencyCode)
            .HasMaxLength(10)
            .HasDefaultValue("KES")
            .IsRequired();

        builder.Property(po => po.ExchangeRate)
            .HasColumnType("decimal(18, 6)")
            .HasDefaultValue(1.0m)
            .IsRequired();

        builder.Property(po => po.PaymentTermsId)
            .HasMaxLength(20)
            .HasDefaultValue("30");

        builder.Property(po => po.PaymentMethod)
            .HasMaxLength(20)
            .HasDefaultValue("IE");

        builder.Property(po => po.WarehouseCode)
            .HasMaxLength(50)
            .HasDefaultValue("STORE1");

        builder.Property(po => po.RequestedBy)
            .HasMaxLength(100);

        builder.Property(po => po.Responsible)
            .HasMaxLength(100);

        builder.Property(po => po.ExternalReference)
            .HasMaxLength(200);

        builder.Property(po => po.HeaderText)
            .HasMaxLength(500);

        builder.Property(po => po.DeliveryAddress)
            .HasMaxLength(500);

        builder.Property(po => po.TotalCurrencyAmount)
            .HasColumnType("decimal(18, 2)")
            .HasDefaultValue(0m)
            .IsRequired();

        builder.Property(po => po.IsSyncedToErp)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(po => po.ErpSyncStatus)
            .HasMaxLength(50);

        builder.Property(po => po.ErpSyncMessage)
            .HasMaxLength(500);

        builder.Property(po => po.CreatedAtUtc)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(po => po.UpdatedAtUtc)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(po => po.LastSyncedAtUtc)
            .HasColumnType("datetime2");

        builder.HasOne(po => po.Supplier)
            .WithMany(s => s.PurchaseOrders)
            .HasForeignKey(po => po.SupplierId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("FK_PurchaseOrders_Suppliers");
    }
}
