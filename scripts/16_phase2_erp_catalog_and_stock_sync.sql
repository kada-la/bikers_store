USE SALES_DB;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- =========================================================================
-- 16_phase2_erp_catalog_and_stock_sync.sql
-- Phase 2 Migration:
--   1. Convert store.categories.CategoryID from INT IDENTITY to NVARCHAR(50)
--   2. Convert store.products.ProductID & CategoryID from INT to NVARCHAR(50)
--      and add Unit4 inventory sync fields (ReservedQuantity, UnitOfMeasure,
--      WarehouseCode, IsStocked, LastSyncedAtUtc)
--   3. Widen CategoryName to NVARCHAR(100) and ProductName to NVARCHAR(200)
--   4. Allow Price >= 0 so ERP items without a unit price can sync cleanly
--   5. Convert store.sale_items.ProductID from INT to NVARCHAR(50)
--   6. Recreate foreign keys, indexes, and store.vw_sales_summary
-- =========================================================================

SET XACT_ABORT ON;
GO

BEGIN TRY
    BEGIN TRANSACTION;

    -- 1. Drop dependent foreign keys & view if they exist
    IF OBJECT_ID('store.FK_SaleItems_Products', 'F') IS NOT NULL
        ALTER TABLE store.sale_items DROP CONSTRAINT FK_SaleItems_Products;

    IF OBJECT_ID('store.FK_Products_Categories', 'F') IS NOT NULL
        ALTER TABLE store.products DROP CONSTRAINT FK_Products_Categories;

    IF OBJECT_ID('store.FK_Products_Suppliers', 'F') IS NOT NULL
        ALTER TABLE store.products DROP CONSTRAINT FK_Products_Suppliers;

    IF OBJECT_ID('store.vw_sales_summary', 'V') IS NOT NULL
        DROP VIEW store.vw_sales_summary;

    -- 2. Migrate store.categories (INT IDENTITY -> NVARCHAR(50))
    IF EXISTS (
        SELECT 1
        FROM sys.columns c
        INNER JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID('store.categories')
          AND c.name = 'CategoryID'
          AND t.name = 'int'
    )
    BEGIN
        CREATE TABLE store.categories_new (
            CategoryID NVARCHAR(50) NOT NULL,
            CategoryName NVARCHAR(100) NOT NULL,
            Description NVARCHAR(255) NULL,
            IsActive BIT NOT NULL CONSTRAINT DF_Categories_IsActive_New DEFAULT (1),
            LastSyncedAtUtc DATETIME2 NULL,
            CONSTRAINT PK_Categories_New PRIMARY KEY CLUSTERED (CategoryID)
        );

        INSERT INTO store.categories_new (CategoryID, CategoryName, Description, IsActive, LastSyncedAtUtc)
        SELECT
            CAST(CategoryID AS NVARCHAR(50)),
            CategoryName,
            Description,
            IsActive,
            NULL
        FROM store.categories;

        DROP TABLE store.categories;

        EXEC sp_rename 'store.categories_new', 'categories';
        EXEC sp_rename 'store.PK_Categories_New', 'PK_Categories', 'OBJECT';
        EXEC sp_rename 'store.DF_Categories_IsActive_New', 'DF_Categories_IsActive', 'OBJECT';
    END
    ELSE
    BEGIN
        ALTER TABLE store.categories ALTER COLUMN CategoryName NVARCHAR(100) NOT NULL;

        IF COL_LENGTH('store.categories', 'LastSyncedAtUtc') IS NULL
            ALTER TABLE store.categories ADD LastSyncedAtUtc DATETIME2 NULL;
    END

    -- 3. Migrate store.products (INT IDENTITY -> NVARCHAR(50) + inventory columns)
    IF EXISTS (
        SELECT 1
        FROM sys.columns c
        INNER JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID('store.products')
          AND c.name = 'ProductID'
          AND t.name = 'int'
    )
    BEGIN
        CREATE TABLE store.products_new (
            ProductID NVARCHAR(50) NOT NULL,
            ProductName NVARCHAR(200) NOT NULL,
            CategoryID NVARCHAR(50) NOT NULL,
            SupplierId NVARCHAR(50) NULL,
            Description NVARCHAR(255) NULL,
            Price DECIMAL(10, 2) NOT NULL CONSTRAINT CK_Products_Price_NonNegative_New CHECK (Price >= 0),
            StockQuantity INT NOT NULL CONSTRAINT DF_Products_StockQuantity_New DEFAULT (0) CONSTRAINT CK_Products_Stock_NonNegative_New CHECK (StockQuantity >= 0),
            ReservedQuantity INT NOT NULL CONSTRAINT DF_Products_ReservedQuantity_New DEFAULT (0) CONSTRAINT CK_Products_Reserved_NonNegative_New CHECK (ReservedQuantity >= 0),
            UnitOfMeasure NVARCHAR(20) NULL,
            WarehouseCode NVARCHAR(50) NULL,
            IsStocked BIT NOT NULL CONSTRAINT DF_Products_IsStocked_New DEFAULT (1),
            IsActive BIT NOT NULL CONSTRAINT DF_Products_IsActive_New DEFAULT (1),
            LastSyncedAtUtc DATETIME2 NULL,
            CONSTRAINT PK_Products_New PRIMARY KEY CLUSTERED (ProductID)
        );

        INSERT INTO store.products_new (
            ProductID,
            ProductName,
            CategoryID,
            SupplierId,
            Description,
            Price,
            StockQuantity,
            ReservedQuantity,
            UnitOfMeasure,
            WarehouseCode,
            IsStocked,
            IsActive,
            LastSyncedAtUtc
        )
        SELECT
            CAST(ProductID AS NVARCHAR(50)),
            ProductName,
            CAST(CategoryID AS NVARCHAR(50)),
            SupplierId,
            Description,
            Price,
            StockQuantity,
            0,
            N'UN',
            NULL,
            1,
            IsActive,
            NULL
        FROM store.products;

        DROP TABLE store.products;

        EXEC sp_rename 'store.products_new', 'products';
        EXEC sp_rename 'store.PK_Products_New', 'PK_Products', 'OBJECT';
        EXEC sp_rename 'store.CK_Products_Price_NonNegative_New', 'CK_Products_Price_NonNegative', 'OBJECT';
        EXEC sp_rename 'store.DF_Products_StockQuantity_New', 'DF_Products_StockQuantity', 'OBJECT';
        EXEC sp_rename 'store.CK_Products_Stock_NonNegative_New', 'CK_Products_Stock_NonNegative', 'OBJECT';
        EXEC sp_rename 'store.DF_Products_ReservedQuantity_New', 'DF_Products_ReservedQuantity', 'OBJECT';
        EXEC sp_rename 'store.CK_Products_Reserved_NonNegative_New', 'CK_Products_Reserved_NonNegative', 'OBJECT';
        EXEC sp_rename 'store.DF_Products_IsStocked_New', 'DF_Products_IsStocked', 'OBJECT';
        EXEC sp_rename 'store.DF_Products_IsActive_New', 'DF_Products_IsActive', 'OBJECT';
    END
    ELSE
    BEGIN
        ALTER TABLE store.products ALTER COLUMN ProductName NVARCHAR(200) NOT NULL;
        ALTER TABLE store.products ALTER COLUMN CategoryID NVARCHAR(50) NOT NULL;

        IF COL_LENGTH('store.products', 'ReservedQuantity') IS NULL
            ALTER TABLE store.products ADD ReservedQuantity INT NOT NULL CONSTRAINT DF_Products_ReservedQuantity DEFAULT (0);

        IF COL_LENGTH('store.products', 'UnitOfMeasure') IS NULL
            ALTER TABLE store.products ADD UnitOfMeasure NVARCHAR(20) NULL;

        IF COL_LENGTH('store.products', 'WarehouseCode') IS NULL
            ALTER TABLE store.products ADD WarehouseCode NVARCHAR(50) NULL;

        IF COL_LENGTH('store.products', 'IsStocked') IS NULL
            ALTER TABLE store.products ADD IsStocked BIT NOT NULL CONSTRAINT DF_Products_IsStocked DEFAULT (1);

        IF COL_LENGTH('store.products', 'LastSyncedAtUtc') IS NULL
            ALTER TABLE store.products ADD LastSyncedAtUtc DATETIME2 NULL;
    END

    -- 4. Migrate store.sale_items.ProductID (INT -> NVARCHAR(50))
    IF EXISTS (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID('store.sale_items')
          AND name = 'IX_SaleItems_ProductID'
    )
        DROP INDEX IX_SaleItems_ProductID ON store.sale_items;

    IF EXISTS (
        SELECT 1
        FROM sys.columns c
        INNER JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID('store.sale_items')
          AND c.name = 'ProductID'
          AND t.name = 'int'
    )
    BEGIN
        ALTER TABLE store.sale_items ALTER COLUMN ProductID NVARCHAR(50) NOT NULL;
    END

    -- 5. Recreate foreign keys
    IF OBJECT_ID('store.FK_Products_Categories', 'F') IS NULL
        ALTER TABLE store.products
            ADD CONSTRAINT FK_Products_Categories
            FOREIGN KEY (CategoryID) REFERENCES store.categories(CategoryID);

    IF OBJECT_ID('store.Suppliers', 'U') IS NOT NULL AND OBJECT_ID('store.FK_Products_Suppliers', 'F') IS NULL
        ALTER TABLE store.products
            ADD CONSTRAINT FK_Products_Suppliers
            FOREIGN KEY (SupplierId) REFERENCES store.Suppliers(SupplierId)
            ON DELETE SET NULL;

    IF OBJECT_ID('store.FK_SaleItems_Products', 'F') IS NULL
        ALTER TABLE store.sale_items
            ADD CONSTRAINT FK_SaleItems_Products
            FOREIGN KEY (ProductID) REFERENCES store.products(ProductID);

    -- 6. Recreate helpful non-clustered indexes
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('store.products') AND name = 'IX_Products_CategoryID')
        CREATE NONCLUSTERED INDEX IX_Products_CategoryID ON store.products (CategoryID);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('store.products') AND name = 'IX_Products_SupplierId')
        CREATE NONCLUSTERED INDEX IX_Products_SupplierId ON store.products (SupplierId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('store.products') AND name = 'IX_Products_WarehouseCode')
        CREATE NONCLUSTERED INDEX IX_Products_WarehouseCode ON store.products (WarehouseCode);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('store.sale_items') AND name = 'IX_SaleItems_ProductID')
        CREATE NONCLUSTERED INDEX IX_SaleItems_ProductID ON store.sale_items (ProductID);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
GO

-- 7. Recreate sales summary view against migrated string keys
CREATE VIEW store.vw_sales_summary AS
SELECT
    s.SaleID,
    CONCAT(c.FirstName, ' ', c.LastName) AS CustomerName,
    p.ProductName,
    si.Quantity,
    si.TotalAmount AS TotalSaleAmount
FROM store.sales s
JOIN store.sale_items si
    ON s.SaleID = si.SaleID
JOIN store.products p
    ON si.ProductID = p.ProductID
JOIN store.customers c
    ON s.CustomerID = c.CustomerID;
GO
