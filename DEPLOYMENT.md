# NexCart Cloud Deployment Guide

This guide covers deploying **NexCart** to:
- **Frontend**: Vercel (`ecommerce-frontend`)
- **Backend**: Microsoft Azure App Service (`.NET 10`, `ecommerce-backend`)
- **Database**: Azure SQL Database (`ApplicationDbContext`)
- **Payments**: Razorpay (Test Mode first, then Live Mode after verification)

> [!IMPORTANT]
> Never commit real `.env` files, database passwords, JWT signing keys, or Razorpay secrets into Git. Configure all secrets directly in Azure App Service Environment Variables and Vercel Project Environment Variables.

---

## 1. Architecture & Cross-Origin Communication

In cloud production, the Vercel frontend (`https://<your-app>.vercel.app`) and Azure App Service backend (`https://<your-api>.azurewebsites.net`) run on different origins:
- **HTTPS**: Both Vercel and Azure App Service enforce HTTPS. `Program.cs` uses `ForwardedHeadersMiddleware` (`X-Forwarded-For` and `X-Forwarded-Proto`) + `UseHsts()` + `UseHttpsRedirection()` so Azure's TLS termination is recognized correctly.
- **Cookies**: `Auth__CookieSameSite=None` ensures `HttpOnly`, `Secure`, `SameSite=None` cookies (`nexcart_access`, `nexcart_refresh`) are sent across origins when Axios sets `withCredentials: true`.
- **CSRF Protection**: `AuthController` issues both the `XSRF-TOKEN` cookie and the `X-CSRF-TOKEN` response header (exposed via CORS `WithExposedHeaders("X-CSRF-TOKEN")`). `axiosClient.js` captures `X-CSRF-TOKEN` in memory (falling back to `document.cookie` locally) and sends `X-XSRF-TOKEN` on mutating requests.
- **Uploaded Product Images**: Relative `/uploads/products/...` paths returned by the backend are resolved against the backend origin derived from `VITE_API_BASE_URL` via `resolveMediaUrl()` in `src/utils/formatters.js`.

---

## 2. Azure SQL Database Setup

1. In the **Azure Portal**, create an **Azure SQL Database** (and logical SQL Server if you don't have one).
2. Under the SQL Server's **Networking** blade:
   - Enable **Allow Azure services and resources to access this server** (so Azure App Service can connect).
   - Temporarily add your local machine's public IP address to the firewall rules if you plan to run EF Core migrations from your local terminal.
3. Build your ADO.NET SQL Server connection string:
   ```text
   Server=tcp:<YOUR_SERVER>.database.windows.net,1433;Initial Catalog=NexCartEcommerceDb;Persist Security Info=False;User ID=<YOUR_ADMIN_USER>;Password=<YOUR_STRONG_PASSWORD>;MultipleActiveResultSets=False;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;
   ```

---

## 3. EF Core Migrations (SQL Server)

The backend runs `await db.Database.MigrateAsync()` automatically on startup (`DbInitializer.SeedAsync`), and you can also apply migrations explicitly before deploying:

```bash
cd ecommerce-backend/src/EcommerceApi

# Restore local dotnet-ef tool if not already restored
dotnet tool restore

# Apply SQL Server migrations to Azure SQL Database
ConnectionStrings__DefaultConnection="Server=tcp:<YOUR_SERVER>.database.windows.net,1433;Initial Catalog=NexCartEcommerceDb;Persist Security Info=False;User ID=<YOUR_ADMIN_USER>;Password=<YOUR_STRONG_PASSWORD>;MultipleActiveResultSets=False;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;" \
  dotnet tool run dotnet-ef database update --context ApplicationDbContext
```

To generate a new SQL Server migration after model changes:
```bash
cd ecommerce-backend/src/EcommerceApi
dotnet tool run dotnet-ef migrations add <MigrationName> --context ApplicationDbContext --output-dir Data/Migrations
```

---

## 4. Azure App Service Deployment (Backend API)

1. Create an **Azure App Service (Web App)**:
   - **Runtime stack**: `.NET 10 (LTS)` (Linux or Windows; Linux recommended).
   - **HTTPS Only**: Enable under **Settings -> Configuration / TLS/SSL**.
   - **Persistent Storage for Local Uploads** (if using local `wwwroot/uploads` instead of external image URLs/Blob Storage): In Linux App Service App Settings, set `WEBSITES_ENABLE_APP_SERVICE_STORAGE=true`.
   - **Health Check**: Under **Monitoring -> Health check**, set the path to `/api/health`.
2. Configure **Environment Variables** (**Settings -> Environment variables -> App settings**):
   - `ASPNETCORE_ENVIRONMENT` = `Production`
   - `Database__Provider` = `SqlServer`
   - `ConnectionStrings__DefaultConnection` = `<Azure SQL connection string>`
   - `JWT_SECRET_KEY` = `<cryptographically random 64+ char secret>`
   - `Jwt__Issuer` = `EcommerceApi`
   - `Jwt__Audience` = `EcommerceFrontend`
   - `Jwt__ExpirationMinutes` = `30`
   - `Jwt__RefreshTokenDays` = `7`
   - `Razorpay__KeyId` = `<rzp_test_...>`
   - `Razorpay__KeySecret` = `<your Razorpay secret>`
   - `Razorpay__WebhookSecret` = `<your Razorpay webhook secret>`
   - `Razorpay__AllowMockWhenUnconfigured` = `false`
   - `Auth__CookieSameSite` = `None`
   - `Cors__AllowedOrigins__0` = `https://<your-vercel-app>.vercel.app` (no trailing slash; add `__1` if you also use a custom domain)
   - `Seed__AdminEmail` = `admin@<your-domain>.com`
   - `Seed__AdminPassword` = `<strong initial admin password>`
   - `Seed__EnableDemoData` = `false`
   - *(Optional SMTP)* `Email__SmtpHost`, `Email__SmtpPort`, `Email__SmtpUsername`, `Email__SmtpPassword`, `Email__FromAddress`
3. Publish and deploy the backend:
   ```bash
   cd ecommerce-backend
   dotnet publish src/EcommerceApi/EcommerceApi.csproj -c Release -o ./publish
   ```
   Deploy `./publish` via Azure CLI (`az webapp deploy`), VS Code Azure App Service extension, or GitHub Actions.
4. Verify the deployment:
   - `GET https://<your-api>.azurewebsites.net/api/health` -> `200 OK` with `{"status":"Healthy","databaseProvider":"SqlServer",...}`
   - `GET https://<your-api>.azurewebsites.net/swagger` -> `404 Not Found` (Swagger is disabled in Production).

---

## 5. Vercel Deployment (React + Vite Frontend)

1. Import the repository in **Vercel** and configure the project:
   - **Root Directory**: `ecommerce-frontend`
   - **Framework Preset**: `Vite`
   - **Build Command**: `npm run build`
   - **Output Directory**: `dist`
   - `ecommerce-frontend/vercel.json` is already included to rewrite client-side routes (`/(.*)`) to `/index.html`.
2. Set **Environment Variables** in Vercel (**Project Settings -> Environment Variables**):
   - `VITE_API_BASE_URL` = `https://<your-api>.azurewebsites.net/api`
3. Deploy the project.
4. Copy the final Vercel production URL (e.g. `https://nexcart.vercel.app`) and confirm it matches `Cors__AllowedOrigins__0` on Azure App Service (exact origin, no trailing slash).

---

## 6. Razorpay Webhook Configuration

Keep **Test Mode** enabled until end-to-end checkout, verification, webhook, and refund tests pass.

1. In the **Razorpay Dashboard** (Test Mode), go to **Account & Settings -> Webhooks -> + Add New Webhook**.
2. **Webhook URL**:
   ```text
   https://<your-api>.azurewebsites.net/api/payments/razorpay/webhook
   ```
3. **Secret**: Generate a strong webhook secret and save the exact same value in Azure App Service as `Razorpay__WebhookSecret`.
4. **Active Events** (select all 4):
   - `payment.captured`
   - `payment.failed`
   - `refund.processed`
   - `refund.failed`
5. Note: `PaymentsController` reads the raw request body and verifies `X-Razorpay-Signature` with constant-time HMAC-SHA256 (`PaymentService.HandleWebhookAsync`), while `WebhookEvents` deduplicates events by `EventId`.

---

## 7. Production Configuration Checklist

- [ ] `ASPNETCORE_ENVIRONMENT=Production` on Azure App Service
- [ ] `Database__Provider=SqlServer` and valid Azure SQL `ConnectionStrings__DefaultConnection`
- [ ] `JWT_SECRET_KEY` is 64+ random characters (never a dev/placeholder string)
- [ ] `Razorpay__AllowMockWhenUnconfigured=false`
- [ ] `Razorpay__KeyId`, `Razorpay__KeySecret`, and `Razorpay__WebhookSecret` set in Azure App Settings (Test keys first)
- [ ] `Auth__CookieSameSite=None` on Azure App Service
- [ ] `Cors__AllowedOrigins__0` set to exact `https://...` Vercel URL (no trailing slash)
- [ ] `VITE_API_BASE_URL` set in Vercel to `https://<your-api>.azurewebsites.net/api` (no secrets in `VITE_*`)
- [ ] Azure App Service **HTTPS Only** enabled and Health Check path set to `/api/health`
- [ ] Razorpay webhook pointing to `https://<your-api>.azurewebsites.net/api/payments/razorpay/webhook`
- [ ] Initial Admin password rotated or seeded via `Seed__AdminEmail` / `Seed__AdminPassword` and `Seed__EnableDemoData=false`
- [ ] *(Operational note)* If admins upload product images from the dashboard rather than pasting external CDN URLs, ensure Azure App Service storage persistence (`WEBSITES_ENABLE_APP_SERVICE_STORAGE=true`) is enabled or migrate `IFileStorageService` to Azure Blob Storage for multi-instance scale-out.
