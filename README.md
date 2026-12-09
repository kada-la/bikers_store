# Landscape Alliance Stores — Inventory Management System (`Stores.slnx`)

An ASP.NET Core (.NET 10) Clean Architecture Inventory Management System integrated with **Unit4 Business World (ERP)** WebAPI (`v1`), supporting Supplier Management, ERP Product/Category/Stock Synchronization, Stock Replenishment & Purchase Orders, Sales/Dispatch tracking, and Executive Reporting.

---

## Architecture Overview

| Project | Layer / Role |
| :--- | :--- |
| `src/InventoryManagementSystem.Domain` | Core entities (`Category`, `Product`, `Supplier`, `Sale`, `SaleItem`, `PurchaseOrder`, `PurchaseOrderLine`), `Result<T>` pattern. |
| `src/InventoryManagementSystem.Application` | Business services, DTOs, Unit4 client contracts (`IUnit4SupplierClient`, `IUnit4CatalogClient`, `IUnit4PurchasingClient`), repository & `IUnitOfWork` interfaces. |
| `src/InventoryManagementSystem.Infrastructure` | EF Core `SalesDbContext` (SQL Server), entity configurations, repositories, and typed Unit4 `HttpClient` integrations. |
| `Stores.WebAPI` | Secured REST API (JWT Bearer auth, rate limiting, CORS, OpenAPI + Scalar UI). |
| `Stores.MVC` | Server-rendered ASP.NET Core MVC web application (encrypted Cookie/Session auth, anti-forgery protection). |
| `Stores.Client` | Blazor WebAssembly SPA consuming `Stores.WebAPI`. |

---

## Prerequisites

- **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)**
- **SQL Server** (LocalDB, SQL Server Express, or Developer Edition) + `sqlcmd` or SSMS
- **Unit4 Business World WebAPI** access (base URL, company/client code, and a valid Unit4 user account)

---

## Setup Instructions (After Cloning)

### 1. Clone the Repository

```bash
git clone <repository-url>
cd bikers_store
```

### 2. Configure Environment Variables (`.env`)

Copy `.env.example` to `.env` in the repository root and fill in your environment values:

```powershell
Copy-Item .env.example .env
```

Edit `.env` with your local SQL Server and Unit4 ERP values:

```env
# SQL Server (Windows Integrated Auth example)
ConnectionStrings__DefaultConnection=Server=localhost;Database=SALES_DB;Trusted_Connection=True;TrustServerCertificate=True;

# Or SQL Server Authentication example
# ConnectionStrings__DefaultConnection=Server=<host>;Database=SALES_DB;User Id=<user>;Password=<password>;Encrypt=True;TrustServerCertificate=False;

# Unit4 Business World ERP Integration
Unit4__BaseUrl=https://<your-unit4-host>/<webapi-path>/
Unit4__CompanyId=<your-company-code>
Unit4__SupplierReportId=<supplier-ib-report-id>
Unit4__DefaultEntityRelationValue=<entity-code>
Unit4__DefaultInstitutionRelationValue=<institution-code>

# Web API & Blazor Client Connectivity
Cors__AllowedOrigins=https://localhost:7254,http://localhost:5108
WebApi__BaseUrl=https://localhost:7119

# JWT Authentication (required for Stores.WebAPI — minimum 32 random characters)
Jwt__SecretKey=<replace-with-random-secret-at-least-32-chars>
Jwt__Issuer=Stores.WebAPI
Jwt__Audience=Stores.Client
Jwt__ExpiryMinutes=480
```

> **Security Note:** `.env` and `Stores.Client/wwwroot/appsettings.json` are git-ignored. Never commit real credentials, secrets, or ERP URLs.

### 3. Configure Blazor Client Settings *(Only Required for `Stores.Client`)*

If you plan to run the Blazor WebAssembly frontend (`Stores.Client`), copy the example config:

```powershell
Copy-Item Stores.Client\wwwroot\appsettings.example.json Stores.Client\wwwroot\appsettings.json
```

Update `Stores.Client/wwwroot/appsettings.json` to match your local `Stores.WebAPI` URL and Unit4 company code:

```json
{
  "WebApi": {
    "BaseUrl": "https://localhost:7119"
  },
  "Unit4": {
    "CompanyId": "<your-company-code>"
  }
}
```

### 4. Initialize & Migrate the SQL Server Database (`SALES_DB`)

Run the SQL scripts in order against your SQL Server instance (using PowerShell + `sqlcmd` or SSMS). Replace `localhost` if using a named instance such as `localhost\SQLEXPRESS`:

```powershell
$server = "localhost"

# 1. Create database
sqlcmd -S $server -b -i scripts/1_create_database.sql

# 2. Core schema, constraints, views, procedures & indexes
sqlcmd -S $server -d SALES_DB -b -i scripts/2_table_creation.sql
sqlcmd -S $server -d SALES_DB -b -i scripts/3_data_insertion.sql
sqlcmd -S $server -d SALES_DB -b -i scripts/9_constraints_and_data_integrity.sql
sqlcmd -S $server -d SALES_DB -b -i scripts/10_views.sql
sqlcmd -S $server -d SALES_DB -b -i scripts/11_stored_proceedures.sql
sqlcmd -S $server -d SALES_DB -b -i scripts/12_indexes_and_performance.sql

# 3. Phase 1 — Suppliers & Product-Supplier relationship
sqlcmd -S $server -d SALES_DB -b -i scripts/14_suppliers_table.sql
sqlcmd -S $server -d SALES_DB -b -i scripts/15_add_supplier_to_products.sql

# 4. Phase 2 — Unit4 String IDs (Category & Product) & ERP Catalog Sync columns
sqlcmd -S $server -d SALES_DB -b -i scripts/16_phase2_erp_catalog_and_stock_sync.sql

# 5. Phase 3 — Replenishment thresholds & Purchase Orders schema
sqlcmd -S $server -d SALES_DB -b -i scripts/17_phase3_replenishment_and_purchase_orders.sql
```

*(Note: Scripts `4` through `8` and `13` are ad-hoc exploration/reporting query examples and do not need to be executed during setup.)*

### 5. Restore & Build the Solution

```bash
dotnet restore Stores.slnx
dotnet build Stores.slnx
```

---

## Running the Application

You can run **Option A** (standalone MVC app) or **Option B** (WebAPI + Blazor WASM SPA).

### Option A: Run `Stores.MVC` (Standalone Server-Rendered App)

```bash
dotnet run --project Stores.MVC --launch-profile https
```

- **HTTPS:** `https://localhost:7268`
- **HTTP:** `http://localhost:5135`

### Option B: Run `Stores.WebAPI` + `Stores.Client` (REST API + Blazor WebAssembly)

Open **two terminals**:

**Terminal 1 — Start the Web API:**
```bash
dotnet run --project Stores.WebAPI --launch-profile https
```
- **API Base URL:** `https://localhost:7119` (`http://localhost:5048`)
- **Interactive API Docs (Scalar, Development only):** `https://localhost:7119/scalar/v1`

**Terminal 2 — Start the Blazor WASM Client:**
```bash
dotnet run --project Stores.Client --launch-profile https
```
- **Blazor App URL:** `https://localhost:7254` (`http://localhost:5108`)

---

## Quick Walkthrough After Startup

1. **Sign In:** Log in using your Unit4 Business World credentials (the backend silently applies `Unit4__CompanyId` from `.env`).
2. **Sync Catalog & Stock (Phase 2):**
   - Go to **Categories** → click **Sync from Unit4** to import ERP Product Groups.
   - Go to **Products** → click **Sync All Active from Unit4** (or **Sync STORE1 Stocked Only**) to import products, warehouse stock levels, and unit prices.
3. **Browse & Manage Suppliers (Phase 1):**
   - Go to **Suppliers** → use **Query Unit4 Live** to browse paginated Unit4 suppliers (automatically cached locally), import a vendor by ID, or create a supplier using dynamic Unit4 Supplier Groups.
4. **Purchase Orders & Replenishment (Phase 3):**
   - Go to **Purchase Orders** → click **Sync STORE1 POs from Unit4** to pull live warehouse purchase orders.
   - Open the **Low-Stock Replenishment Queue** tab to select under-threshold items and raise a pre-filled Purchase Order.
   - Open **Unit4 Requisitions (Live)** to inspect recent ERP requisitions and pull their linked Purchase Orders.
