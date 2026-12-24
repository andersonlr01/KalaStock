# KalaStock

KalaStock is a single-warehouse inventory app built with C#, ASP.NET Core MVC 8, and Entity Framework Core. Search for a product by barcode, record incoming or outgoing stock, and see which items need replenishment.

The Razor dashboard and REST API share the same [inventory rules](Services/Inventory.cs). The dashboard uses Bootstrap and JavaScript for filtering, barcode feedback, and stock management.

## Run locally

1. Open [KalaStock.sln](KalaStock.sln) in Visual Studio with the .NET 8 SDK and ASP.NET web development tools installed.
2. Select **KalaStock** as the startup project and run the **KalaStock** profile. Open [localhost:5147](http://localhost:5147) if the browser does not open automatically.
3. Choose **Create account** and use a password of at least 10 characters. The first account becomes the administrator. Later accounts start as viewers.

The [launch profile](Properties/launchSettings.json) enables sample data when no categories exist. The app creates a local SQLite database named `kala.db` and keeps it between runs.

## Try a stock adjustment

On a fresh demo database, open **Reorder** and find **Dot grid notebook** by its GTIN, `96385074`. It starts with 4 units and a reorder point of 5.

1. Return to **Products**, enter `10` under **Adjustment**, and select **Apply**. The balance rises to 14 and the notebook leaves the reorder list.
2. Apply `-3` to record an issue of three units. **Recent movements** now shows both changes, the user who recorded them, and the resulting balances.
3. Filter by **Stationery** and choose **Export CSV** to download the matching inventory.

## Access levels

| Role | Permissions |
| --- | --- |
| Viewer | Browse products, review stock movements, and export inventory |
| Operator | All viewer permissions plus stock adjustments |
| Admin | All operator permissions plus product, category, and user role management |

After a role change, sign in again to start a session with the new permissions.

## Inventory rules

- **Product identity** — KalaStock checks GTIN-8, GTIN-12, GTIN-13, and GTIN-14 check digits. A normalized 14-digit key prevents duplicate entries with different leading zeros. Validation does not verify registration with GS1.
- **Stock integrity** — Each adjustment saves the new balance and movement together. The app rejects zero adjustments, negative resulting balances, and deletion of products with remaining stock.
- **Concurrent edits** — A revision field detects conflicting writes. The dashboard also rejects stale product edits.
- **Reordering** — Products at or below their reorder point appear in **Reorder**.

## REST API

Sign in, then open [Swagger UI](http://localhost:5147/swagger) in the same browser. Requests use the session cookie. Swagger adds the required `X-Kala: 1` header for writes.

| Method | Endpoint | Purpose |
| --- | --- | --- |
| GET | `/api/categories` | List categories |
| GET | `/api/products?q=tea` | Search by name or barcode |
| GET | `/api/products/{id}` | Retrieve one product |
| GET | `/api/gtin/{code}` | Validate a GTIN and look up its local product |
| POST | `/api/products` | Create a product |
| PUT | `/api/products/{id}` | Update product details |
| POST | `/api/products/{id}/stock` | Adjust stock with a signed quantity such as `{"delta": -3}` |
| DELETE | `/api/products/{id}` | Remove a product with zero stock |

## Integration checks

[Checks](tests/Checks.cs) is a standalone integration test executable. Run it from the solution directory by setting the **Checks** project's working directory to the folder containing `KalaStock.sln` in your IDE. It uses an in-process ASP.NET Core server and a temporary SQLite database. A successful run exits with code 0.

The checks cover authentication, role boundaries, request validation, GTIN lookup, duplicate prevention, stock limits, stale edits, and CSV export.

## Deployment notes

SQLite is the tested default. The [project file](KalaStock.csproj) also includes an optional SQL Server build configuration that requires the `SqlServer` build property set to `true` and a `ConnectionStrings__Kala` environment variable. This configuration has not been tested.

The local demo allows open registration and uses `EnsureCreated` for database setup. Before deploying publicly, restrict registration, provision the administrator account, configure HTTPS, and plan schema migrations.
