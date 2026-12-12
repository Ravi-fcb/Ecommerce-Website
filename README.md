# NexCart — Full-Stack E-Commerce Management System

NexCart is a production-ready, full-stack E-Commerce Management System built with **ASP.NET Core 10 Web API**, **Entity Framework Core 10**, **Microsoft SQL Server / SQLite**, **ASP.NET Core Identity + HttpOnly JWT & Refresh Token Rotation**, **Razorpay Payment Gateway**, and **React 18 + Vite + Tailwind CSS + Recharts**.

See [ARCHITECTURE.md](./ARCHITECTURE.md) for the system design reference and [DEPLOYMENT.md](./DEPLOYMENT.md) for step-by-step cloud deployment instructions (Vercel + Azure App Service + Azure SQL + Razorpay).

---

## 1. Project Overview

NexCart implements a complete online storefront and administrative console with server-authoritative pricing, atomic concurrency-safe inventory management, Razorpay checkout and webhook reconciliation, partial and full refund processing, and cookie-based authentication with CSRF protection.

---

## 2. Features

- **Customer Storefront**: Catalog browsing with category, price, featured, and stock filters; product detail galleries; verified-purchase reviews; persistent cart and wishlist; coupon code validation; saved shipping addresses; order tracking and cancellation.
- **Payments & Refunds (Razorpay)**:
  - Server-computed order totals and Razorpay order creation.
  - Constant-time HMAC-SHA256 payment signature verification (`POST /api/payments/razorpay/verify`).
  - Raw-body HMAC-SHA256 webhook verification (`POST /api/payments/razorpay/webhook`) with persisted `WebhookEvents` deduplication and out-of-order event protection.
  - Customer cancellation of unpaid orders (immediate cancel without refund) and paid orders (real Razorpay refund confirmation before cancelling and restoring stock).
  - Admin partial and full refunds with cumulative `RefundedAmount` tracking, `PartialRefund` vs `FullyRefunded` states, `RefundPending` timeout safety, idempotency keys, optional explicit inventory restocking, and full `RefundTransactions` audit history.
- **Inventory & Concurrency**:
  - Atomic conditional SQL stock decrements (`WHERE Id = @id AND StockQuantity >= @qty`) inside database transactions to prevent negative stock and concurrent overselling.
  - Atomic conditional stock restoration (`WHERE Id = @id AND InventoryDeducted = 1`) preventing duplicate stock restoration.
- **Authentication & Security**:
  - `HttpOnly`, `SameSite` access and refresh token cookies with refresh token rotation and reuse detection (Bearer headers also supported for API/automated clients).
  - Double-submit CSRF protection (`XSRF-TOKEN` cookie + `X-XSRF-TOKEN` header) for cookie-authenticated mutations.
  - Access token revocation on logout (`RevokedTokens`) and session invalidation via `TokenVersion` on password change or account suspension.
  - Account lockout after 5 failed login attempts, fixed-window rate limiting on auth endpoints, magic-byte file upload validation (JPEG/PNG/WebP), and environment-aware exception handling.
- **Admin Console**:
  - Executive KPI & Recharts analytics dashboard, product & category CRUD with image uploads, inventory threshold management, order fulfillment & refund management, customer suspension, coupon management, and review moderation.

---

## 3. Technology Stack

- **Backend**: ASP.NET Core 10 Web API, C#, Entity Framework Core 10, ASP.NET Core Identity, JWT Bearer / HttpOnly Cookies, Swagger/OpenAPI, xUnit + `WebApplicationFactory`.
- **Database**: Microsoft SQL Server (Production) & SQLite (Local Development / Automated Integration Tests).
- **Frontend**: React 18, Vite 6, Tailwind CSS 3, React Router 6, Axios, Recharts, Lucide Icons, Vitest + React Testing Library.
- **Payments**: Razorpay Orders, Refunds, and Webhooks API.

---

## 4. Architecture Overview

The backend follows a clean layered architecture:

1. **Controllers** (`Controllers/`, `Controllers/Admin/`): Thin HTTP adapters handling routing, `[Authorize]` / `[Authorize(Roles = "Admin")]`, rate limiting, and auth cookie issuance.
2. **Services & Interfaces** (`Services/`, `Interfaces/`): Business logic (`PaymentService`, `OrderService`, `AuthService`, `ProductService`, `CartService`, `CouponService`, `AdminAnalyticsService`, `FileStorageService`, `RazorpayGatewayClient`).
3. **Data & Models** (`Data/`, `Models/`): EF Core `ApplicationDbContext` (SQL Server) and `SqliteApplicationDbContext` (SQLite), domain entities (`Order`, `OrderItem`, `Payment`, `RefundTransaction`, `WebhookEvent`, `RefreshToken`, `RevokedToken`, `Product`, `Category`, `Cart`, `Wishlist`, `Coupon`, `Address`, `Review`), and `DbInitializer`.
4. **Middleware** (`Middleware/`): `ExceptionHandlingMiddleware` and `CsrfValidationMiddleware`.

---

## 5. Folder Structure

```text
ecommerce-platform/
├── ARCHITECTURE.md
├── DEPLOYMENT.md
├── README.md
├── .gitignore
├── ecommerce-backend/
│   ├── EcommerceApi.sln
│   ├── .env.example
│   ├── dotnet-tools.json
│   ├── src/EcommerceApi/
│   │   ├── Configuration/
│   │   ├── Controllers/
│   │   ├── Data/
│   │   │   ├── Migrations/          # SQL Server migrations (ApplicationDbContext)
│   │   │   └── Migrations/Sqlite/   # SQLite migrations (SqliteApplicationDbContext)
│   │   ├── DTOs/
│   │   ├── Interfaces/
│   │   ├── Middleware/
│   │   ├── Models/
│   │   ├── Repositories/
│   │   ├── Services/
│   │   ├── appsettings.json
│   │   ├── appsettings.Development.json
│   │   └── appsettings.Production.json
│   └── tests/EcommerceApi.Tests/
└── ecommerce-frontend/
    ├── package.json
    ├── vercel.json
    ├── vite.config.js
    ├── .env.example
    └── src/
        ├── api/
        ├── components/
        ├── context/
        ├── pages/
        ├── test/
        └── utils/
```

---

## 6. Database Schema Overview

- **Identity & Auth**: `Users` (`ApplicationUser` with `TokenVersion`), `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`, `RefreshTokens`, `RevokedTokens`.
- **Catalog**: `Categories`, `Products` (with `CK_Product_StockQuantity_NonNegative` check constraint, unique `Slug` and `SKU`), `Reviews`.
- **Shopping**: `Carts`, `CartItems`, `Wishlists`, `WishlistItems`, `Addresses`, `Coupons`.
- **Orders & Payments**: `Orders` (with `RefundedAmount`, `InventoryDeducted`), `OrderItems`, `Payments` (with `Amount`, `RefundedAmount`, `IsMock`, unique filtered `RazorpayOrderId` & `RazorpayPaymentId`), `RefundTransactions` (individual refund audit records with unique `RazorpayRefundId` and `IdempotencyKey`), `WebhookEvents` (unique `EventId` deduplication).

---

## 7. Prerequisites

- **.NET 10 SDK** (`dotnet --version`)
- **Node.js 20+ & npm** (`node -v`, `npm -v`)
- **Microsoft SQL Server 2019/2022** (optional for local dev; SQLite is preconfigured in `appsettings.Development.json`)
- **Razorpay Test Account** (optional in Development when `Razorpay:AllowMockWhenUnconfigured=true`; required for live/production mode)

---

## 8. Backend Installation

```bash
cd ecommerce-backend
dotnet restore EcommerceApi.sln
dotnet build EcommerceApi.sln
```

---

## 9. Frontend Installation

```bash
cd ecommerce-frontend
cp .env.example .env
npm install
```

---

## 10. Environment Configuration

Copy the example environment files and populate secrets via environment variables (never commit `.env` files):

- Backend template: `ecommerce-backend/.env.example`
  - `Database__Provider`: `SqlServer` (production) or `Sqlite` (local dev)
  - `ConnectionStrings__DefaultConnection`: SQL Server connection string (required when `Database__Provider=SqlServer`)
  - `JWT_SECRET_KEY`: Minimum 32-character cryptographically random signing key (required in non-development environments)
  - `Razorpay__KeyId`, `Razorpay__KeySecret`, `Razorpay__WebhookSecret`
  - `Razorpay__AllowMockWhenUnconfigured`: Must be `false` in Production (startup fails if `true` outside Development)
  - `Email__SmtpHost`, `Email__SmtpPort`, `Email__SmtpUsername`, `Email__SmtpPassword`
  - `Auth__CookieSameSite`: `Lax` (same-site / Vite proxy) or `None` (cross-origin HTTPS)
  - `Cors__AllowedOrigins__0`: Allowed frontend origin URL
- Frontend template: `ecommerce-frontend/.env.example`
  - `VITE_API_BASE_URL`: `/api` (local Vite proxy) or `https://your-api-domain.com/api` (production). Never store secrets in `VITE_*` variables.

---

## 11. Database Migration Commands

Both SQL Server (`ApplicationDbContext`) and SQLite (`SqliteApplicationDbContext`) use `Database.MigrateAsync()` at startup. Existing `ecommerce_dev.db` databases previously initialized with `EnsureCreatedAsync()` are automatically upgraded and baselined into `__EFMigrationsHistory` without deleting existing data.

### SQL Server Migrations

```bash
cd ecommerce-backend/src/EcommerceApi

# Apply migrations to SQL Server
dotnet tool run dotnet-ef database update --context ApplicationDbContext

# Add a new SQL Server migration after model changes
dotnet tool run dotnet-ef migrations add <MigrationName> --context ApplicationDbContext --output-dir Data/Migrations
```

### SQLite Migrations

```bash
cd ecommerce-backend/src/EcommerceApi

# Apply migrations to SQLite
dotnet tool run dotnet-ef database update --context SqliteApplicationDbContext

# Add a new SQLite migration after model changes
dotnet tool run dotnet-ef migrations add <MigrationName> --context SqliteApplicationDbContext --output-dir Data/Migrations/Sqlite
```

---

## 12. Development Startup Instructions

### Terminal 1 — Backend API (`http://localhost:5050`)

```bash
cd ecommerce-backend/src/EcommerceApi
ASPNETCORE_ENVIRONMENT=Development dotnet run --urls http://localhost:5050
```

- Swagger UI: `http://localhost:5050/swagger`
- Health Check (verifies DB connectivity): `http://localhost:5050/api/health`
- Seeded Development Accounts (seeded only in `Development` or when `Seed__EnableDemoData=true`):
  - Customer: `customer@nexcart.com` / `Customer@123` (`/login`)
  - Admin: `admin@nexcart.com` / `Admin@12345` (`/admin/login`)

### Terminal 2 — Frontend Dev Server (`http://localhost:5173`)

```bash
cd ecommerce-frontend
npm run dev
```

Vite proxies `/api` and `/uploads` requests to `http://localhost:5050`, keeping authentication cookies same-origin during local development.

---

## 13. Razorpay Test Configuration

1. **Test Mode Keys**: Set `Razorpay__KeyId`, `Razorpay__KeySecret`, and `Razorpay__WebhookSecret` in your environment.
2. **Development Sandbox Fallback**: When keys are blank in `Development` (`appsettings.Development.json` has `AllowMockWhenUnconfigured: true`), the payment page displays the Razorpay Test Sandbox Simulator exercising HMAC-SHA256 verification and inventory atomicity. Mock mode is strictly prohibited in non-Development environments.
3. **Webhooks**: Configure your Razorpay Dashboard webhook URL to `https://your-domain.com/api/payments/razorpay/webhook` for `payment.captured`, `payment.failed`, `refund.processed`, and `refund.failed`.

---

## 14. Test Execution Instructions

### Backend Integration Tests (xUnit + `WebApplicationFactory`)

```bash
cd ecommerce-backend
dotnet test EcommerceApi.sln
```

### Frontend Tests (Vitest + React Testing Library)

```bash
cd ecommerce-frontend
npm test
```

---

## 15. Production Deployment Instructions (Azure App Service + Azure SQL + Vercel)

See [DEPLOYMENT.md](./DEPLOYMENT.md) for the complete step-by-step cloud deployment checklist. Summary:

1. **Provision Azure SQL Database & Apply Migrations**:
   ```bash
   cd ecommerce-backend/src/EcommerceApi
   dotnet tool restore
   ConnectionStrings__DefaultConnection="Server=tcp:<YOUR_SERVER>.database.windows.net,1433;Initial Catalog=NexCartEcommerceDb;User ID=<USER>;Password=<PASSWORD>;Encrypt=True;TrustServerCertificate=False;" \
     dotnet tool run dotnet-ef database update --context ApplicationDbContext
   ```
2. **Build & Deploy Backend to Azure App Service (`.NET 10`)**:
   ```bash
   cd ecommerce-backend
   dotnet publish src/EcommerceApi/EcommerceApi.csproj -c Release -o ./publish
   ```
   Configure Azure App Settings from `ecommerce-backend/.env.example`: `ASPNETCORE_ENVIRONMENT=Production`, `Database__Provider=SqlServer`, `ConnectionStrings__DefaultConnection`, `JWT_SECRET_KEY`, `Razorpay__KeyId`, `Razorpay__KeySecret`, `Razorpay__WebhookSecret`, `Razorpay__AllowMockWhenUnconfigured=false`, `Cors__AllowedOrigins__0=https://<your-app>.vercel.app`, `Auth__CookieSameSite=None`, `Seed__EnableDemoData=false`, and optional `Seed__AdminEmail` / `Seed__AdminPassword` and `Email__Smtp*`. Set Azure Health Check path to `/api/health`.
3. **Deploy Frontend to Vercel (`ecommerce-frontend`)**:
   - Set Root Directory to `ecommerce-frontend` (`vercel.json` is included for SPA rewrites).
   - Set `VITE_API_BASE_URL=https://<your-api>.azurewebsites.net/api` in Vercel Environment Variables and deploy (`npm run build` -> `dist/`).
4. **Configure Razorpay Webhook**:
   - Point Razorpay webhook URL to `https://<your-api>.azurewebsites.net/api/payments/razorpay/webhook` for `payment.captured`, `payment.failed`, `refund.processed`, and `refund.failed`.

---

## 16. Security Considerations

- **HttpOnly Cookies + Cross-Origin CSRF**: JWT access and refresh tokens are stored in `HttpOnly`, `SameSite` cookies (`Secure` over HTTPS/Production, `SameSite=None` in Production) rather than `localStorage`, paired with double-submit `XSRF-TOKEN` / `X-XSRF-TOKEN` validation and CORS-exposed `X-CSRF-TOKEN` header delivery for cross-origin Vercel + Azure App Service deployments.
- **Trade-off**: Bearing tokens are also accepted in `Authorization: Bearer` headers for non-browser API clients and integration tests; cookie-authenticated state-changing endpoints require the matching CSRF header.
- **No Hardcoded Production Secrets**: `appsettings.json` and `appsettings.Production.json` contain empty secret placeholders; startup fails if production JWT or database secrets are missing or use development placeholders.
- **Server-Authoritative Commerce**: Prices, discounts, taxes, shipping, payment amounts, and inventory deductions/restorations are enforced exclusively on the backend inside database transactions.
- **Upload & Error Hardening**: Product image uploads verify file magic bytes (`JPEG`, `PNG`, `WebP`) in addition to extension and 5 MB limit; unhandled `500` errors conceal internal exception details and stack traces outside Development.
