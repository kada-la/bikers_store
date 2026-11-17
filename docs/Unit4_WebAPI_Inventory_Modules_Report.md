# Unit4 WebAPI — Inventory Management Modules Analysis Report

> **Status:** Phase 2 Live Endpoint Verification Complete (Swagger `2.0`: 775 paths, 1,337 schemas, 79 module tags)  
> **System:** Landscape Alliance Stores (`Stores` / `InventoryManagementSystem`)  
> **API Version:** `v1` (Unit4 Business World WebAPI Preview)  
> **Purpose:** Architectural mapping of Unit4 ERP WebAPI modules to support the transition from `BikersStore` to the **Landscape Alliance Stores Inventory Management System**, abstracting direct Unit4 module usage behind a clean interface.

---

## 1. Analysis of Core Identified Modules (`Procurement`, `Purchase orders`, `Purchasing`)

Inspection of the Swagger operations under **Procurement**, **Purchase orders**, and **Purchasing** reveals a complete **Procure-to-Pay (P2P) & Stock Replenishment** pipeline that maps onto the existing `Stores` entities (`Category`, `Product`, `Supplier`, `Sale`) while enabling live ERP inventory lifecycle operations:

| Sub-Module / Endpoint | Unit4 Operation | Mapping to `Stores` (Inventory Management) |
| :--- | :--- | :--- |
| **Catalog & Categories**<br>`GET /v1/purchasing/productsearch/categories`<br>`GET /v1/purchasing/products`<br>`GET /v1/products` | Retrieves configured product search categories and product items from Unit4 Requisition XP by company ID and search criteria. | **Sync with `Categories` and `Products` tables.** Allows Stores Managers to pull official ERP product codes, descriptions, and categories instead of maintaining duplicate local items manually. |
| **Purchase Lists (Store Templates)**<br>`GET /v1/objects/purchase-lists`<br>`POST / PUT / DELETE /v1/purchasing/purchaselists`<br>`DELETE /v1/purchasing/purchaselists/{templateId}`<br>`DELETE /v1/purchasing/purchaselists/{templateId}/{sequenceNo}` | Creates, updates, and deletes pre-approved purchase list templates and template lines in Requisitions XP. | **Standard Store Stock Lists / Reorder Templates.** Supports recurring replenishment kits and categorized store lists (e.g., Field Equipment, Lab Consumables, Office Supplies). |
| **Purchase Requisitions**<br>`GET /v1/objects/requisitions`<br>`GET / POST / PATCH / DELETE /v1/me/purchasing/requisitions`<br>`GET / PATCH / DELETE /v1/me/purchasing/requisitions/{requisitionId}`<br>`PATCH /v1/me/purchasing/requisitions/{requisitionId}/{lineNumber}` | Creates, retrieves, updates (status, name, lines, accounting dimensions), or closes (`status = C`) requisitions for the authenticated user and company. | **Stock Replenishment Requests.** When a product in `Stores` falls below its reorder threshold (`StockQuantity`), Stores Managers can raise and track a Unit4 Requisition directly from the web app. |
| **Purchase Orders (POs)**<br>`GET /v1/objects/purchase-orders`<br>`POST /v1/purchase-orders`<br>`GET / PATCH / DELETE /v1/purchase-orders/{orderNumber}`<br>`GET /v1/orders/status/{purchaseName}`<br>`GET /v1/purchasing/orders/status/{purchaseName}` | Full CRUD on Purchase Orders by order number and company ID, plus active purchase status lookup by purchase name and user ID. | **Supplier Order Management.** Links directly to the **`Suppliers`** module (`SupplierId`) and **`Products`** to issue official POs and monitor live fulfillment status. |
| **Order Confirmations**<br>`POST /v1/orderconfirmationimport` | Processes an order confirmation object to import confirmations through Unit4 `PO40`. | **Supplier Acknowledgment.** Records vendor confirmations (confirmed pricing, quantities, and expected delivery schedules) against open POs. |
| **Goods Received (Stock In)**<br>`POST /v1/purchasing/goodsreceived/{orderId}` | Creates goods received entries in Unit4 based on the Purchase Order ID. | **Primary Inventory "Stock-In" Trigger.** Logging physical delivery against a PO records the Goods Received Note (GRN) in Unit4 **and** increments `Product.StockQuantity` in the local `Stores` database. |

### Observed Constraints from Swagger Definitions
- **Single-ID Retrieval Pattern:** `GET /v1/purchase-orders/{orderNumber}` and `GET /v1/me/purchasing/requisitions/{requisitionId}` retrieve records by individual ID, similar to `/v1/suppliers/{supplierId}`. Bulk/paginated grids will likely rely on `/v1/objects/*`, `Information Browser Reports`, or `Query`.
- **Requisition Field & Accounting Rules:**
  - `POST /v1/me/purchasing/requisitions`: All fields not marked optional are required; optional fields are ignored on create except accounting information.
  - `PATCH /v1/me/purchasing/requisitions/{requisitionId}`: Only supports updating requisition status, requisition name, and adding/removing lines.
  - `PATCH /v1/me/purchasing/requisitions/{requisitionId}/{lineNumber}`: Only accounting information is patched, and validation errors may not propagate cleanly (the framework reverts invalid fields), making pre-validation against master data attributes important.
- **Purchase List Behavior:** Fields marked both optional and required are actually required when creating/updating purchase lists.

---

## 2. Other Promising Modules Inferred from the Unit4 Catalog

Beyond `Procurement`, `Purchase orders`, and `Purchasing`, the full 79-module Swagger catalog contains several supporting modules relevant to an internal **Stores & Inventory Management System** at Landscape Alliance (CIFOR-ICRAF):

### Tier 1: Bulk Data Retrieval & Stock Reporting (Performance & Grids)
- **`Information Browser Reports` & `Information Browser Objects`**:
  - Already proven via Report `2103` for supplier listing (`Unit4SupplierClient`). Can execute custom/standard Unit4 Information Browser reports for **Open Purchase Orders**, **Goods Received History**, **Inventory Valuation**, and **Stock/Product Master Lists** without timeout issues.
- **`Query` & `Report Engine Reports`**:
  - Useful when REST list endpoints do not return all required fields or filter criteria for paginated dashboards.

### Tier 2: Internal Stock Issuance ("Stock Out") & Accounting Dimensions
In `BikersStore`, stock exited via retail **`Sales`** to **`Customers`**. In an organizational Stores workflow, items are issued internally to **Staff, Projects, Programmes, or Work Orders**, and requisitions require valid accounting dimensions:
- **`Projects`, `Programmes`, `Research programmes`, `Research teams`, & `Research resources`**:
  - Requisitions, POs, and internal store dispatches can be charged to official Project, Programme, or Research Team codes.
- **`Employees`**:
  - Resolves staff requesters and recipients when issuing stock internally (adapting or complementing the legacy `Customers` concept).
- **`Work orders` & `Service Order`**:
  - Links spare parts, maintenance materials, or equipment dispatched from Stores to facility, fleet, or IT work orders.
- **`Intercompany resources` & `Companies`**:
  - Supports cross-unit or multi-company context validation (`CompanyId`).

### Tier 3: Master Data Lookups, Dropdowns & Schema Discovery
- **`Attributes`, `Attribute Values`, & `Attribute Relations`**:
  - Unit4 Business World stores reference classifications (such as **Warehouse/Store Locations**, **Units of Measure (UoM)**, **Product Groups**, **Cost Centers**, **GL Accounts**, **Supplier Groups**, and **Payment Methods**) as Attributes.
  - Querying `Attribute Values` dynamically populates UI dropdowns and prevents silent PATCH validation rollbacks on accounting dimensions.
- **`Objects` & `Object details`**:
  - Exposes metadata schemas (such as `/v1/objects/purchase-orders`, `/v1/objects/requisitions`, `/v1/objects/purchase-lists`) to verify required fields, lengths, and read-only object projections prior to building DTOs.
- **`Extend and relate` & `Relations` & `Custom fields`**:
  - Inspects custom extension fields and entity relationships (similar to existing mandatory `ENTITY` / `INSTITUTION` relation attributes on suppliers).

### Tier 4: Approvals, Workflow & Financial Matching
- **`My Tasks`, `My Tasks Actions`, & `Task Management` (`WfSubstituteRule`, `WfSupervisorRule`)**:
  - Allows supervisors and budget holders to view pending requisition/PO/supplier approvals and trigger **Approve / Reject** actions directly within the `Stores` UI.
- **`Notifications` & `Mobile Notification`**:
  - Surfaces workflow alerts (pending receipts, approval requests, or rejected requisitions).
- **`Asutrans` (Supplier Ledger Transactions) & `Invoice Control`**:
  - Enables visibility into supplier AP transactions and **3-Way Matching** (Purchase Order ↔ Goods Received Note ↔ Supplier Invoice).
- **`Document archive`, `Electronic Documents`, `Batch Documents`, & `WAF Documents`**:
  - Supports attaching or viewing **Delivery Notes**, **Packing Lists**, and **Inspection Certificates** alongside Goods Received entries.

### Tier 5: Multi-Currency, Governance & Accounting Controls
- **`Currency Codes` & `Exchange rates`**:
  - Supports multi-currency procurement and cost valuation across vendor quotes and POs.
- **`Users` & `Roles`**:
  - Maps authenticated Unit4 users and roles to fine-grained `Stores` capabilities (e.g., *Storekeeper*, *Requisitioner*, *Approver*).
- **`Periods`, `Posting Cycles`, `Transaction Types`, & `Transaction Series`**:
  - Validates open accounting periods before submitting transactions and inspects official numbering series.

---

## 3. End-to-End Stores Architecture & Evolution Map

```mermaid
flowchart LR
    subgraph MasterData["1. Master Data & Catalog"]
        SUP["Supplier API<br/>(/v1/suppliers + Report 2103 +<br/>/v1/objects/supplier-groups)"]
        PROD["Products, Categories & Prices<br/>(/v1/objects/products + product-groups-info +<br/>purchase-prices + Report 34)"]
        ATTR["Dimensions & Governance<br/>(/v1/objects/attributes & attribute-values +<br/>currency-codes + periods + transaction-types)"]
    end

    subgraph Inbound["2. Inbound Stock (Procure-to-Stock)"]
        REQ["Requisitions<br/>(/v1/me/purchasing/requisitions)"]
        PO["Purchase Orders<br/>(/v1/purchase-orders + /v1/objects/purchase-orders +<br/>/v1/query/purchase-orders)"]
        GRN["Goods Received (Stock In)<br/>(/v1/purchasing/goodsreceived/{orderId} +<br/>/v1/objects/goods-receipt-notes)"]
    end

    subgraph StoreDB["3. Stores Local DB & Live Stock"]
        INV[("Inventory Ledger & Stock Levels<br/>(/v1/objects/stock-levels +<br/>/v1/objects/stocked-transactions)")]
    end

    subgraph Outbound["4. Outbound Stock (Warehouse / Store Issues)"]
        ISSUE["Warehouse Orders & Store Dispatches<br/>(/v1/query/warehouse-order-details -> STORE1)"]
    end

    SUP --> PO
    PROD --> REQ
    ATTR --> REQ
    REQ --> PO --> GRN
    GRN -->|"+ Increment Stock"| INV
    INV -->|"- Decrement Stock"| ISSUE
```

---

## 4. Recommended Phased Roadmap

1. **Phase 1 — Supplier Management (Completed):**
   - Live Unit4 authentication, Report `2103` bulk supplier sync, Supplier CRUD, status close/reopen, and local SQL Server caching.
   - *(Enhancement identified)*: Live supplier groups can also be fetched from `GET /v1/objects/supplier-groups?companyId=GG` or Report `2115` (`SUPPLIERGROUPS`).
2. **Phase 2 — ERP Product, Category, Price & Stock Level Synchronization:**
   - Requisition XP search endpoints (`/v1/purchasing/productsearch/categories`, `/v1/purchasing/products`, `/v1/products`) are not configured/erroring in `GG`.
   - Instead, integrate directly against **`GET /v1/objects/product-groups-info`**, **`GET /v1/objects/products`** (and **`GET /v1/query/products`**), **`GET /v1/objects/stock-levels`** (and **`GET /v1/query/stock-levels`**), and **`GET /v1/objects/purchase-prices`** (plus **Report `34`** as a proven fallback), filtering/prioritizing store items (`warehouse eq 'STORE1'` or `productGroup eq 'OFFCSUPPLIES'`).
3. **Phase 3 — Stock Replenishment (Purchase Lists, Requisitions & Purchase Orders):**
   - Use **`GET /v1/objects/purchase-orders`** / **`GET /v1/query/purchase-orders`** alongside **`POST / PATCH /v1/purchase-orders`** and **`/v1/me/purchasing/requisitions`**.
   - Use `filter` / `select` parameters on `/v1/objects/requisitions`, `projects`, and `work-orders` to avoid table-scan timeouts.
4. **Phase 4 — Goods Receiving ("Stock In") & Internal Stock Issuance ("Stock Out"):**
   - **Stock In:** Read historical/pending GRNs via **`GET /v1/objects/goods-receipt-notes`** and stocked movements via **`GET /v1/objects/stocked-transactions?companyId=GG&posted=true`**, paired with **`POST /v1/purchasing/goodsreceived/{orderId}`**.
   - **Stock Out:** Model internal store dispatches/warehouse orders using insights from **`GET /v1/query/warehouse-order-details`** (which confirms active `STORE1` warehouse orders with `numberType: "WH"`, `requisitioner`, `unitPrice`, and `account`).

---

## 5. Live Preview Probe Verification (`companyId=GG`)

All endpoints below were probed live against the Unit4 preview tenant (`companyId=GG`, `offset=0`, `limit=5` on list queries, 15s timeout per request) using parameters verified from `Unit4_Prev_API_Doc.json`:

### Confirmed Working (`200 OK`) & Fast Reference Endpoints
| Endpoint | HTTP Status | Payload Size | Verified Key Fields / Live Observations |
| :--- | :---: | :---: | :--- |
| `GET /v1/objects/product-groups-info` | `200` | `3,792 B` | `productGroup`, `description`, `status` (`"N"`/`"C"`), `costAccount`, `saleAccount`, `inventoryAccount` |
| `GET /v1/objects/products` | `200` | `6,915 B` | `productId` (e.g. `"ST10312"`), `productDescription`, `productGroup`, `mainSupplierId` (`"CM9998"`), `unit` (`"UN"`), `status`, nested `inventoryInformation` (`warehouse: "STORE1"`, `isStocked: true`, `averageStockValue: 0.22`), `purchaseInformation`, `purchasePricing` |
| `GET /v1/query/products` | `200` | `837 B` | Compact projection: `productId`, `productDescription`, `productGroup`, `mainSupplierId`, `unit`, `status`, `contractId` |
| `GET /v1/objects/stock-levels` | `200` | `1,983 B` | `product`, `productDescription`, `warehouse` (`"STORE1"`), `location`, `stockQuantity`, `available`, `reserved`, `amount`, `unit`, `batchId`, `serialNumber` |
| `GET /v1/query/stock-levels` | `200` | `987 B` | Lightweight projection: `product`, `productDescription`, `warehouse`, `stockQuantity`, `available`, `reserved`, `unit` |
| `GET /v1/objects/purchase-prices` | `200` | `2,339 B` | `supplierProduct` (`"ST10312"`), `unitPrice` (`0.22`), `currencyCode` (`"USD"`), `unit`, `supplierId`, `dateFrom`, `dateTo`, `minimumOrderQuantity` |
| `GET /v1/objects/goods-receipt-notes` | `200` | `7,102 B` | `orderNumber`, `supplierId`, `deliveredQuantity`, `deliveryDate`, `commitedUnitPrice`, `amountDelivered`, `status`, `transactionType: "GR"`, dimensions (`C1`, `B0`, `BF`, `A28`, `23`) |
| `GET /v1/objects/purchase-orders` | `200` | `25,665 B` | Full PO headers + accounting/currency (`currencyCode: "KES"`, `orderNumber`, `orderStatus`, `requestedBy`, `paymentTermsId`) |
| `GET /v1/query/purchase-orders` | `200` | `1,687 B` | PO lines (`orderNumber`, `lineNumber`, `productId`, `productDescription`, `quantity`, `deliveredNumber`, `currencyAmount`, `requestedBy`) |
| `GET /v1/query/warehouse-order-details` | `200` | `1,410 B` | Warehouse dispatches/orders (`warehouse: "STORE1"`, `numberType: "WH"`, `orderNumber`, `product: "ST10287"`, `requisitioner`, `unitPrice`, `account`, `status`) |
| `GET /v1/informationbrowser/reports/34/results` | `200` | `4,512 B` | Shared IB report *ICRAF Product List by Groups* (`productId`, `productDescription`, `productGroup`, `mainSupplierId`, `unit`, `status: "Active"/"Closed"`) |
| `GET /v1/objects/supplier-groups` | `200` | `3,935 B` | `supplierGroupId`, `description`, `currencyCode`, `paymentTermsId`, nested `accounts` (matching IB Report `2115`) |
| `GET /v1/objects/currency-codes` | `200` | `1,347 B` | `currencyCode`, `description`, `currencyUnit`, `numberOfDecimals` |
| `GET /v1/objects/periods` | `200` | `2,836 B` | `period`, `status`, `dateFrom`, `dateTo`, `periodType` |
| `GET /v1/objects/transaction-types` | `200` | `1,018 B` | `transactionType`, `transactionSeries`, `description`, `status` |
| `GET /v1/objects/attributes` & `/attribute-values` | `200` | `2,788 B` / `1,807 B` | Master attribute definitions and attribute lookup values |
| `GET /v1/objects/purchase-lists` | `200` | `2 B` | Empty `[]` |
| `GET /v1/purchasing/orders/status/a?userId=KADA` | `200` | `2 B` | Empty `[]` (no active user purchases matching filter for `KADA`) |

### Conditional, Restricted, or Timed-Out Endpoints Observed
| Endpoint | Result | Cause / Required Action |
| :--- | :---: | :--- |
| `GET /v1/objects/stocked-transactions` | `400` | Returns `"At least one of the parameters 'posted', 'historical' should be set to 'true'"` — pass `posted=true` and/or `historical=true`. |
| `GET /v1/purchasing/productsearch/categories`<br>*(both bare and `isFilter=true`)* | `404` | `"Failed to get categories. Make sure configuration is correct"` — Requisition XP product search is not configured in `GG`. |
| `GET /v1/purchasing/products` & `GET /v1/products`<br>*(with `searchCriteria=a` / `ST`)* | `500` | Matches action routing once `searchCriteria` is supplied, but server throws an internal Requisition XP configuration exception in `GG`. |
| `GET /v1/me/tasks` | `403` | `"User is not authorized"` — requires workflow task role/permissions not granted to preview user `KADA`. |
| `GET /v1/objects/requisitions`, `/objects/projects`, `/objects/work-orders`, `/query/requisitions` | Timeout (`>15s`) | Unfiltered top-level scans timed out (likely large tables or locks) — test with narrower OData `filter` / `select` or higher timeout when implementing Phase 3. |
| `GET /v1/informationbrowser/reports/{100075,63,64}/results?isSystem=true`<br>`GET /v1/informationbrowser/reports/{9,416}/results`<br>`GET /v1/informationbrowser/objects/{...}/results` | Timeout (`>15s`) | Generic `/v1/objects/*` and `/v1/query/*` replace these cleanly for Phase 2 with sub-second/fast `200 OK` responses. |

---

## Appendix: Complete Unit4 WebAPI `v1` Swagger Module Catalog (79 Modules)

<details>
<summary>Full alphabetical module index copied from Unit4 Preview Swagger UI for upcoming deep-dive inspection</summary>

1. Absences
2. Adapter configurations
3. Asutrans
4. Attribute Relations
5. Attribute Values
6. Attributes
7. Batch Documents
8. Cases
9. Companies
10. Contract accounting
11. Csp
12. Currency Codes
13. Custom fields
14. Customers
15. Discovery
16. Document archive
17. Education units
18. Electronic Documents
19. Element Type
20. Employee balance setups
21. Employee balances
22. Employee competences
23. Employees
24. Exchange rates
25. Extend and relate
26. Financial Statements Batch
27. GSE Factor Management
28. Imported Expense
29. Information Browser Objects
30. Information Browser Reports
31. Intercompany resources
32. Invoice Control
33. Kpi
34. Menus
35. Mobile Notification
36. My Tasks
37. My Tasks Actions
38. Notifications
39. Object details
40. Objects
41. Payroll simulations
42. PayrollSessions
43. Payslips
44. Periods
45. Posting Cycles
46. **Procurement** *(inspected overview)*
47. Programmes
48. Projects
49. Publications
50. **Purchase orders** *(inspected overview)*
51. **Purchasing** *(inspected overview)*
52. Query
53. Rates
54. Relations
55. Report Engine Reports
56. Research meetings
57. Research programmes
58. Research resources
59. Research teams
60. Revenue Recognition
61. Roles
62. Server
63. Service Order
64. Structure Setups
65. Students
66. **Supplier** *(implemented)*
67. Task Management
68. Territorial Structure
69. Transaction Series
70. Transaction Types
71. Travel estimates
72. Travel expenses
73. Travel funds check
74. Travel requests
75. Users
76. WAF Documents
77. WfSubstituteRule
78. WfSupervisorRule
79. Work orders

</details>
