USE SALES_DB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- =========================================================================
-- 17_phase3_replenishment_and_purchase_orders.sql
-- Phase 3 Migration:
--   1. Add ReorderLevel (default 10) & TargetStockLevel (default 50) to store.products
--   2. Create store.purchase_orders (OrderNumber BIGINT PK, FK -> store.Suppliers)
--   3. Create store.purchase_order_lines (Identity PK, FKs -> store.purchase_orders & store.products)
--   4. Create helpful indexes for filtering, replenishment, and line uniqueness
-- =========================================================================

SET XACT_ABORT ON;
GO

BEGIN TRY
    BEGIN TRANSACTION;

    -- 1. Add replenishment threshold columns to store.products
    IF COL_LENGTH('store.products', 'ReorderLevel') IS NULL
    BEGIN
        ALTER TABLE store.products
            ADD ReorderLevel INT NOT NULL
                CONSTRAINT DF_Products_ReorderLevel DEFAULT 10;
    END

    IF COL_LENGTH('store.products', 'TargetStockLevel') IS NULL
    BEGIN
        ALTER TABLE store.products
            ADD TargetStockLevel INT NOT NULL
                CONSTRAINT DF_Products_TargetStockLevel DEFAULT 50;
    END

    -- 2. Create store.purchase_orders table
    IF OBJECT_ID('store.purchase_orders', 'U') IS NULL
    BEGIN
        CREATE TABLE store.purchase_orders
        (
            OrderNumber BIGINT NOT NULL,
            CompanyId NVARCHAR(20) NOT NULL CONSTRAINT DF_PurchaseOrders_CompanyId DEFAULT 'GG',
            SupplierId NVARCHAR(50) NOT NULL,
            OrderDate DATETIME2 NOT NULL,
            DeliveryDate DATETIME2 NULL,
            OrderStatus NVARCHAR(10) NOT NULL CONSTRAINT DF_PurchaseOrders_OrderStatus DEFAULT 'O',
            OrderType NVARCHAR(10) NOT NULL CONSTRAINT DF_PurchaseOrders_OrderType DEFAULT '10',
            CurrencyCode NVARCHAR(10) NOT NULL CONSTRAINT DF_PurchaseOrders_CurrencyCode DEFAULT 'KES',
            ExchangeRate DECIMAL(18, 6) NOT NULL CONSTRAINT DF_PurchaseOrders_ExchangeRate DEFAULT 1.0,
            PaymentTermsId NVARCHAR(20) NULL CONSTRAINT DF_PurchaseOrders_PaymentTermsId DEFAULT '30',
            PaymentMethod NVARCHAR(20) NULL CONSTRAINT DF_PurchaseOrders_PaymentMethod DEFAULT 'IE',
            WarehouseCode NVARCHAR(50) NULL CONSTRAINT DF_PurchaseOrders_WarehouseCode DEFAULT 'STORE1',
            RequestedBy NVARCHAR(100) NULL,
            Responsible NVARCHAR(100) NULL,
            ExternalReference NVARCHAR(200) NULL,
            HeaderText NVARCHAR(500) NULL,
            DeliveryAddress NVARCHAR(500) NULL,
            TotalCurrencyAmount DECIMAL(18, 2) NOT NULL CONSTRAINT DF_PurchaseOrders_TotalCurrencyAmount DEFAULT 0,
            RequisitionNumber BIGINT NULL,
            IsSyncedToErp BIT NOT NULL CONSTRAINT DF_PurchaseOrders_IsSyncedToErp DEFAULT 0,
            ErpSyncStatus NVARCHAR(50) NULL,
            ErpSyncMessage NVARCHAR(500) NULL,
            CreatedAtUtc DATETIME2 NOT NULL CONSTRAINT DF_PurchaseOrders_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
            UpdatedAtUtc DATETIME2 NOT NULL CONSTRAINT DF_PurchaseOrders_UpdatedAtUtc DEFAULT SYSUTCDATETIME(),
            LastSyncedAtUtc DATETIME2 NULL,
            CONSTRAINT PK_PurchaseOrders PRIMARY KEY (OrderNumber),
            CONSTRAINT FK_PurchaseOrders_Suppliers FOREIGN KEY (SupplierId)
                REFERENCES store.Suppliers (SupplierId)
        );

        CREATE NONCLUSTERED INDEX IX_PurchaseOrders_SupplierId
            ON store.purchase_orders (SupplierId);

        CREATE NONCLUSTERED INDEX IX_PurchaseOrders_OrderStatus_OrderDate
            ON store.purchase_orders (OrderStatus, OrderDate DESC);
    END

    -- 3. Create store.purchase_order_lines table
    IF OBJECT_ID('store.purchase_order_lines', 'U') IS NULL
    BEGIN
        CREATE TABLE store.purchase_order_lines
        (
            PurchaseOrderLineId INT IDENTITY(1, 1) NOT NULL,
            OrderNumber BIGINT NOT NULL,
            LineNumber INT NOT NULL,
            ProductId NVARCHAR(50) NOT NULL,
            ProductDescription NVARCHAR(200) NOT NULL,
            ProductText NVARCHAR(500) NULL,
            WarehouseCode NVARCHAR(50) NULL CONSTRAINT DF_PurchaseOrderLines_WarehouseCode DEFAULT 'STORE1',
            UnitOfMeasure NVARCHAR(20) NOT NULL CONSTRAINT DF_PurchaseOrderLines_UnitOfMeasure DEFAULT 'UN',
            Quantity DECIMAL(18, 2) NOT NULL,
            DeliveredQuantity DECIMAL(18, 2) NOT NULL CONSTRAINT DF_PurchaseOrderLines_DeliveredQuantity DEFAULT 0,
            UnitPrice DECIMAL(18, 2) NOT NULL,
            CurrencyAmount DECIMAL(18, 2) NOT NULL,
            AccountCode NVARCHAR(50) NULL CONSTRAINT DF_PurchaseOrderLines_AccountCode DEFAULT '41000',
            TaxCode NVARCHAR(20) NULL CONSTRAINT DF_PurchaseOrderLines_TaxCode DEFAULT '0',
            LineStatus NVARCHAR(10) NOT NULL CONSTRAINT DF_PurchaseOrderLines_LineStatus DEFAULT 'O',
            DeliveryDate DATETIME2 NULL,
            RequisitionNumber BIGINT NULL,
            CONSTRAINT PK_PurchaseOrderLines PRIMARY KEY (PurchaseOrderLineId),
            CONSTRAINT FK_PurchaseOrderLines_Orders FOREIGN KEY (OrderNumber)
                REFERENCES store.purchase_orders (OrderNumber) ON DELETE CASCADE,
            CONSTRAINT FK_PurchaseOrderLines_Products FOREIGN KEY (ProductId)
                REFERENCES store.products (ProductID)
        );

        CREATE UNIQUE NONCLUSTERED INDEX IX_PurchaseOrderLines_OrderNumber_LineNumber
            ON store.purchase_order_lines (OrderNumber, LineNumber);

        CREATE NONCLUSTERED INDEX IX_PurchaseOrderLines_ProductId
            ON store.purchase_order_lines (ProductId);
    END

    COMMIT TRANSACTION;
    PRINT 'Phase 3 migration completed successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    DECLARE @ErrorMessage NVARCHAR(4000) = ERROR_MESSAGE();
    DECLARE @ErrorSeverity INT = ERROR_SEVERITY();
    DECLARE @ErrorState INT = ERROR_STATE();
    RAISERROR (@ErrorMessage, @ErrorSeverity, @ErrorState);
END CATCH
GO
