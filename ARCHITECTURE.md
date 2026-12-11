# Full-Stack E-Commerce Management System — System Architecture & Blueprint

## 1. Complete System Architecture

This platform follows a decoupled **Client–Server N-Tier RESTful Architecture** separating the presentation SPA (`ecommerce-frontend`) from the ASP.NET Core Web API (`ecommerce-backend`).

```
+-------------------------------------------------------------------------+
|                    React 18/19 + Vite SPA (Frontend)                    |
|  Customer Storefront (Catalog, Cart, Wishlist, Checkout, Orders, Prof)  |
|  Admin Console (Analytics/Recharts, Products, Inventory, Orders, Users) |
|  AuthContext + CartContext + Centralized Axios Client (JWT Interceptors)|
+------------------------------------+------------------------------------+
                                     | HTTPS / JSON (REST API + Static Assets)
                                     v
+-------------------------------------------------------------------------+
|                  ASP.NET Core 10 Web API (Backend)                      |
|  Middleware: ExceptionHandling -> CORS -> Serilog/Logging -> Auth/JWT   |
|  Controllers (v1 REST Endpoints, [Authorize], ModelState Validation)    |
|  Services & Interfaces (Business Rules, Totals, Stock Safety, Emails)   |
|  Repositories / EF Core DbContext (Unit of Work / Async Queries)        |
+------------------+-----------------------------------+------------------+
                   | EF Core 10                        | HTTPS / Webhooks
                   v                                   v
+----------------------------------+   +----------------------------------+
|   Microsoft SQL Server (Primary) |   |   Razorpay Payment Gateway API   |
|   (SQLite Dev Fallback Option    |   |   (Orders, Signature Verify,     |
|    when local SQL Server absent) |   |    Webhooks, Refunds - Test Mode)|
+----------------------------------+   +----------------------------------+
```

### Architectural Decisions
1. **.NET 10 Target Framework (`net10.0`)**: Uses ASP.NET Core Web API with minimal startup configuration in `Program.cs`, built-in OpenAPI/Swagger, ASP.NET Core Identity, and JWT Bearer authentication.
2. **Database Provider Strategy**:
   - **Primary**: Microsoft SQL Server (`Microsoft.EntityFrameworkCore.SqlServer`) with dedicated EF Core SQL Server migrations and `decimal(18,2)` precision configurations.
   - **Local macOS Development Support**: Because SQL Server does not run natively on macOS without Docker, `Database:Provider` defaults to `SqlServer` in `appsettings.json`, while supporting `Sqlite` via configuration (`Database:Provider=Sqlite`) for local verification when no SQL Server instance is running.
3. **Price & Inventory Integrity**:
   - Checkout totals (`Subtotal`, `DiscountAmount`, `TaxAmount`, `ShippingCharge`, `TotalAmount`) are **always computed server-side** from database `Product.Price` and `Coupon` rules.
   - Stock deduction uses **atomic conditional updates / transactions** (`StockQuantity >= quantity`) inside a database transaction so stock can never become negative and concurrent/duplicate payment webhooks are idempotent.
4. **Razorpay Test Mode Integration**:
   - Backend creates Razorpay orders via Razorpay REST API (`/v1/orders`) using Basic Auth (`RAZORPAY_KEY_ID:RAZORPAY_KEY_SECRET`).
   - If Razorpay credentials are placeholder/unconfigured in local dev, a clearly marked **Test Simulation Mode** (`Razorpay:AllowMockWhenUnconfigured=true` in Development only) allows full end-to-end testing of order creation, HMAC-SHA256 signature verification, webhook delivery, failure/retry, and refunds using the exact same cryptographic verification pipeline.
5. **Email Notifications**:
   - `IEmailService` with SMTP support (`MailKit` or `System.Net.Mail.SmtpClient`) and an automatic local file/console log sink when SMTP credentials are not configured, persisting notification previews in logs so order confirmations and status updates are verifiable.
6. **Image Uploads**:
   - Local file upload endpoint (`POST /api/admin/products/{id}/images` or `POST /api/admin/uploads`) storing validated images (`.jpg`, `.jpeg`, `.png`, `.webp`, max 5 MB) in `wwwroot/uploads/products/` with static file serving, plus support for external image URLs.

---

## 2. Database Schema & Entity Relationships

### Core Entities (13 Required Tables + Identity Support)

1. **`Users` (`ApplicationUser : IdentityUser<Guid>`)**
   - `Id` (PK, `uniqueidentifier`), `Email` (unique), `UserName`, `PasswordHash`, `FullName`, `PhoneNumber`, `ProfileImageUrl`, `IsActive`, `CreatedAt`, `UpdatedAt`
   - Roles via ASP.NET Core Identity: `Customer`, `Admin`
2. **`Addresses`**
   - `Id` (PK), `UserId` (FK -> Users), `FullName`, `Phone`, `AddressLine1`, `AddressLine2`, `City`, `State`, `PostalCode`, `Country`, `AddressType` (`Home`/`Work`/`Other`), `IsDefault`, `CreatedAt`
3. **`Categories`**
   - `Id` (PK), `Name` (unique), `Slug` (unique), `Description`, `ImageUrl`, `IsActive`, `DisplayOrder`, `CreatedAt`
4. **`Products`**
   - `Id` (PK), `CategoryId` (FK -> Categories, Restrict delete), `Name`, `Slug` (unique), `SKU` (unique), `Description`, `ShortDescription`, `Price` (`decimal(18,2)`), `CompareAtPrice` (`decimal(18,2)?`), `StockQuantity` (`int`, Check `>= 0`), `LowStockThreshold` (`int`, default 10), `Brand`, `ImageUrl`, `GalleryJson` (`nvarchar(max)`), `IsFeatured`, `IsActive`, `AverageRating` (`decimal(3,2)`), `ReviewCount` (`int`), `SoldCount` (`int`), `CreatedAt`, `UpdatedAt`
5. **`Carts`**
   - `Id` (PK), `UserId` (FK -> Users, unique index -> 1 active cart per customer), `AppliedCouponCode`, `UpdatedAt`
6. **`CartItems`**
   - `Id` (PK), `CartId` (FK -> Carts, Cascade), `ProductId` (FK -> Products, Cascade), `Quantity` (`int`, `> 0`), `AddedAt`
   - Unique index on `(CartId, ProductId)`
7. **`Wishlists`**
   - `Id` (PK), `UserId` (FK -> Users, unique index -> 1 wishlist per customer), `CreatedAt`
8. **`WishlistItems`**
   - `Id` (PK), `WishlistId` (FK -> Wishlists, Cascade), `ProductId` (FK -> Products, Cascade), `AddedAt`
   - Unique index on `(WishlistId, ProductId)`
9. **`Coupons`**
   - `Id` (PK), `Code` (unique, uppercase), `Description`, `DiscountType` (`Percentage` | `FixedAmount`), `DiscountValue` (`decimal(18,2)`), `MinOrderAmount` (`decimal(18,2)`), `MaxDiscountAmount` (`decimal(18,2)?`), `UsageLimit` (`int?`), `UsedCount` (`int`), `StartsAt`, `ExpiresAt`, `IsActive`, `CreatedAt`
10. **`Orders`**
    - `Id` (PK), `OrderNumber` (unique, e.g. `ORD-20261211-XXXX`), `UserId` (FK -> Users, Restrict), `Status` (`PendingPayment` | `Confirmed` | `Processing` | `Shipped` | `Delivered` | `Cancelled` | `Refunded` | `PaymentFailed`), `PaymentStatus` (`Pending` | `Paid` | `Failed` | `Refunded`), `Subtotal` (`decimal(18,2)`), `DiscountAmount` (`decimal(18,2)`), `TaxAmount` (`decimal(18,2)`), `ShippingCharge` (`decimal(18,2)`), `TotalAmount` (`decimal(18,2)`), `CouponCode`, `ShippingAddressJson` (snapshot of address at purchase), `TrackingNumber`, `Carrier`, `Notes`, `CancellationReason`, `InventoryDeducted` (`bool`), `CreatedAt`, `UpdatedAt`, `DeliveredAt`, `CancelledAt`
11. **`OrderItems`**
    - `Id` (PK), `OrderId` (FK -> Orders, Cascade), `ProductId` (FK -> Products, Restrict), `ProductName` (snapshot), `ProductSku` (snapshot), `ProductImageUrl` (snapshot), `UnitPrice` (`decimal(18,2)` — preserved at time of purchase), `Quantity`, `LineTotal` (`decimal(18,2)`)
12. **`Payments`**
    - `Id` (PK), `OrderId` (FK -> Orders, Cascade), `UserId` (FK -> Users, Restrict), `Gateway` (`Razorpay`), `RazorpayOrderId` (unique index where not null), `RazorpayPaymentId` (unique index where not null), `RazorpaySignature`, `Amount` (`decimal(18,2)`), `Currency` (`INR`), `Status` (`Created` | `Authorized` | `Captured` | `Failed` | `Refunded`), `FailureReason`, `WebhookEventId`, `RawPayloadJson`, `RefundId`, `RefundAmount`, `CreatedAt`, `PaidAt`, `RefundedAt`
13. **`Reviews`**
    - `Id` (PK), `ProductId` (FK -> Products, Cascade), `UserId` (FK -> Users, Cascade), `Rating` (`int` 1–5), `Title`, `Comment`, `IsVerifiedPurchase` (`bool`), `IsApproved` (`bool`), `AdminReply`, `CreatedAt`, `UpdatedAt`
    - Unique index on `(ProductId, UserId)`

### Relationship Summary
- `Users` 1:N `Addresses`, `Orders`, `Payments`, `Reviews`
- `Users` 1:1 `Carts`, `Wishlists`
- `Categories` 1:N `Products`
- `Carts` 1:N `CartItems` N:1 `Products`
- `Wishlists` 1:N `WishlistItems` N:1 `Products`
- `Orders` 1:N `OrderItems` N:1 `Products`
- `Orders` 1:N `Payments`
- `Products` 1:N `Reviews`

---

## 3. Backend Folder Structure (`/ecommerce-backend`)

```
ecommerce-backend/
├── EcommerceApi.sln
├── .env.example
└── src/
    └── EcommerceApi/
        ├── EcommerceApi.csproj
        ├── Program.cs
        ├── appsettings.json
        ├── appsettings.Development.json
        ├── Configuration/
        │   ├── JwtSettings.cs
        │   ├── RazorpaySettings.cs
        │   ├── StoreSettings.cs
        │   └── EmailSettings.cs
        ├── Controllers/
        │   ├── AuthController.cs
        │   ├── ProductsController.cs
        │   ├── CategoriesController.cs
        │   ├── CartController.cs
        │   ├── WishlistController.cs
        │   ├── OrdersController.cs
        │   ├── PaymentsController.cs
        │   ├── AddressesController.cs
        │   ├── ReviewsController.cs
        │   ├── CouponsController.cs
        │   ├── ProfileController.cs
        │   └── Admin/
        │       ├── AdminDashboardController.cs
        │       ├── AdminProductsController.cs
        │       ├── AdminCategoriesController.cs
        │       ├── AdminInventoryController.cs
        │       ├── AdminOrdersController.cs
        │       ├── AdminCustomersController.cs
        │       ├── AdminCouponsController.cs
        │       └── AdminReviewsController.cs
        ├── Data/
        │   ├── ApplicationDbContext.cs
        │   ├── DbInitializer.cs
        │   └── Migrations/
        ├── DTOs/
        │   ├── Common/ (PagedResult, ApiResponse)
        │   ├── Auth/
        │   ├── Products/
        │   ├── Categories/
        │   ├── Cart/
        │   ├── Wishlist/
        │   ├── Orders/
        │   ├── Payments/
        │   ├── Addresses/
        │   ├── Reviews/
        │   ├── Coupons/
        │   └── Admin/
        ├── Interfaces/
        │   ├── ITokenService.cs
        │   ├── IAuthService.cs
        │   ├── IProductService.cs
        │   ├── ICategoryService.cs
        │   ├── ICartService.cs
        │   ├── IWishlistService.cs
        │   ├── IOrderService.cs
        │   ├── IPaymentService.cs
        │   ├── ICouponService.cs
        │   ├── IReviewService.cs
        │   ├── IAddressService.cs
        │   ├── IAdminAnalyticsService.cs
        │   ├── IEmailService.cs
        │   ├── IFileStorageService.cs
        │   └── IGenericRepository.cs
        ├── Middleware/
        │   └── ExceptionHandlingMiddleware.cs
        ├── Models/ (13 entities + enums)
        ├── Repositories/
        │   └── GenericRepository.cs
        ├── Services/ (Implementations of all interfaces)
        └── wwwroot/uploads/products/
```

---

## 4. Frontend Folder Structure (`/ecommerce-frontend`)

```
ecommerce-frontend/
├── index.html
├── package.json
├── vite.config.js
├── tailwind.config.js
├── .env.example
└── src/
    ├── main.jsx
    ├── App.jsx
    ├── index.css
    ├── api/
    │   ├── axiosClient.js
    │   ├── authApi.js
    │   ├── productsApi.js
    │   ├── cartApi.js
    │   ├── wishlistApi.js
    │   ├── ordersApi.js
    │   ├── paymentsApi.js
    │   ├── profileApi.js
    │   └── adminApi.js
    ├── context/
    │   ├── AuthContext.jsx
    │   ├── CartContext.jsx
    │   └── ToastContext.jsx
    ├── components/
    │   ├── common/ (Navbar, Footer, ProtectedRoute, Pagination, Modal, ConfirmDialog, EmptyState, LoadingSpinner, StarRating, ProductCard, ToastContainer)
    │   └── admin/ (AdminLayout, AdminSidebar, AdminTopbar, StatCard)
    ├── pages/
    │   ├── customer/
    │   │   ├── HomePage.jsx
    │   │   ├── ProductsPage.jsx
    │   │   ├── ProductDetailPage.jsx
    │   │   ├── CartPage.jsx
    │   │   ├── WishlistPage.jsx
    │   │   ├── CheckoutPage.jsx
    │   │   ├── PaymentPage.jsx
    │   │   ├── OrderConfirmationPage.jsx
    │   │   ├── MyOrdersPage.jsx
    │   │   ├── OrderTrackingPage.jsx
    │   │   ├── ProfilePage.jsx
    │   │   ├── LoginPage.jsx
    │   │   └── RegisterPage.jsx
    │   └── admin/
    │       ├── AdminLoginPage.jsx
    │       ├── AdminDashboardPage.jsx
    │       ├── AdminProductsPage.jsx
    │       ├── AdminCategoriesPage.jsx
    │       ├── AdminInventoryPage.jsx
    │       ├── AdminOrdersPage.jsx
    │       ├── AdminCustomersPage.jsx
    │       ├── AdminCouponsPage.jsx
    │       └── AdminReviewsPage.jsx
    └── utils/
        ├── formatters.js
        └── constants.js
```

---

## 5. API Endpoint Documentation (Summary)

### Auth & Profile
- `POST /api/auth/register` — Register customer account
- `POST /api/auth/login` — Customer or Admin login (returns JWT + user profile)
- `GET /api/auth/me` — Get current authenticated user
- `PUT /api/profile` — Update user name, phone
- `PUT /api/profile/password` — Change password

### Public Catalog
- `GET /api/products` — Search, filter (`categoryId`, `minPrice`, `maxPrice`, `featured`, `inStock`), sort (`newest`, `price_asc`, `price_desc`, `popular`, `rating`), paginate (`page`, `pageSize`)
- `GET /api/products/{idOrSlug}` — Product detail with approved reviews & rating breakdown
- `GET /api/categories` — List active categories with product counts

### Customer Shopping & Account (`[Authorize]`)
- `GET /api/cart`, `POST /api/cart/items`, `PUT /api/cart/items/{itemId}`, `DELETE /api/cart/items/{itemId}`, `DELETE /api/cart`, `POST /api/cart/apply-coupon`, `DELETE /api/cart/remove-coupon`
- `GET /api/wishlist`, `POST /api/wishlist/items/{productId}`, `DELETE /api/wishlist/items/{productId}`, `POST /api/wishlist/items/{productId}/move-to-cart`
- `GET /api/addresses`, `POST /api/addresses`, `PUT /api/addresses/{id}`, `DELETE /api/addresses/{id}`
- `POST /api/coupons/validate` — Validate coupon code against current subtotal
- `POST /api/orders/checkout` — Validate stock, snapshot prices, create Order (`PendingPayment`)
- `GET /api/orders`, `GET /api/orders/{id}`, `GET /api/orders/track/{orderNumber}`, `POST /api/orders/{id}/cancel`
- `POST /api/products/{productId}/reviews`, `DELETE /api/reviews/{id}`

### Payments (Razorpay)
- `POST /api/payments/razorpay/create-order` — Create Razorpay order for an existing unpaid Order
- `POST /api/payments/razorpay/verify` — Verify Razorpay HMAC signature, mark order Confirmed & Paid, deduct inventory atomically
- `POST /api/payments/razorpay/failure` — Record payment failure reason for retry flow
- `POST /api/payments/razorpay/webhook` — Verify `X-Razorpay-Signature` webhook header & idempotently process `payment.captured` / `payment.failed` / `refund.processed`

### Admin (`[Authorize(Roles = "Admin")]`)
- `GET /api/admin/dashboard/analytics` — KPIs, monthly sales, revenue breakdown, top-selling products, low-stock alerts, recent orders
- `GET /api/admin/dashboard/sales-report` — Date-range sales & category report
- `GET/POST/PUT/DELETE /api/admin/products`, `POST /api/admin/products/{id}/image`
- `GET/POST/PUT/DELETE /api/admin/categories`
- `GET /api/admin/inventory`, `PATCH /api/admin/inventory/{productId}` — Stock adjustment & low-stock monitor
- `GET /api/admin/orders`, `GET /api/admin/orders/{id}`, `PATCH /api/admin/orders/{id}/status`, `POST /api/admin/orders/{id}/refund`
- `GET /api/admin/customers`, `GET /api/admin/customers/{id}`, `PATCH /api/admin/customers/{id}/status`
- `GET/POST/PUT/DELETE /api/admin/coupons`
- `GET /api/admin/reviews`, `PATCH /api/admin/reviews/{id}/moderate`, `DELETE /api/admin/reviews/{id}`

---

## 6. Implementation Roadmap
- **Phase 1–2**: Backend solution, EF Core DbContext, 13 entities, SQL Server configuration + migrations, seeding.
- **Phase 3–4**: Auth (Identity + JWT + Roles), exception middleware, Product/Category/Upload APIs.
- **Phase 5–6**: Cart, Wishlist, Addresses, Coupons, Orders & Atomic Inventory.
- **Phase 7**: Razorpay order creation, signature verification, webhooks, failure/retry, refunds.
- **Phase 8–9**: Vite + React + Tailwind frontend (Storefront + Admin Dashboard with Recharts).
- **Phase 10–12**: Notifications, sales reports, end-to-end verification, `README.md` & deployment guide.
