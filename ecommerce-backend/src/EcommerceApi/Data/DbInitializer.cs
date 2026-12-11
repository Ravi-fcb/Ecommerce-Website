using System.Text.Json;
using EcommerceApi.DTOs.Addresses;
using EcommerceApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var config = services.GetRequiredService<IConfiguration>();
        var env = services.GetRequiredService<IHostEnvironment>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        if (db.Database.IsSqlite())
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL; PRAGMA busy_timeout=5000;");
            await EnsureSqliteMigrationBaselineAsync(db, logger);
        }

        await db.Database.MigrateAsync();

        // 1. Seed Roles
        string[] roles = { "Admin", "Customer" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole<Guid>(role));
            }
        }

        // In non-development environments, never seed default demo credentials unless explicitly opted in
        var seedDemoData = env.IsDevelopment() || config.GetValue<bool>("Seed:EnableDemoData");

        // 2. Seed Admin account (from env/config in production, or demo default in development)
        var adminEmail = config["Seed:AdminEmail"] ?? (seedDemoData ? "admin@nexcart.com" : null);
        var adminPassword = config["Seed:AdminPassword"] ?? (seedDemoData ? "Admin@12345" : null);
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = "Arjun Mehta (Admin)",
                    PhoneNumber = "+91-9876500001",
                    EmailConfirmed = true,
                    IsActive = true
                };
                var res = await userManager.CreateAsync(adminUser, adminPassword);
                if (res.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
            }
        }

        if (!seedDemoData)
        {
            logger.LogInformation("Production database initialized (demo seed skipped).");
            return;
        }

        var customerEmail = config["Seed:CustomerEmail"] ?? "customer@nexcart.com";
        var customerPassword = config["Seed:CustomerPassword"] ?? "Customer@123";
        var customerUser = await userManager.FindByEmailAsync(customerEmail);
        if (customerUser == null)
        {
            customerUser = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = customerEmail,
                Email = customerEmail,
                FullName = "Priya Sharma",
                PhoneNumber = "+91-9876543210",
                EmailConfirmed = true,
                IsActive = true
            };
            var res = await userManager.CreateAsync(customerUser, customerPassword);
            if (res.Succeeded)
            {
                await userManager.AddToRoleAsync(customerUser, "Customer");
            }
        }

        // Seed a default address for the demo customer
        if (!await db.Addresses.AnyAsync(a => a.UserId == customerUser.Id))
        {
            db.Addresses.Add(new Address
            {
                Id = Guid.NewGuid(),
                UserId = customerUser.Id,
                FullName = "Priya Sharma",
                Phone = "+91-9876543210",
                AddressLine1 = "42 Indiranagar 100 Feet Road",
                AddressLine2 = "Near Metro Station",
                City = "Bengaluru",
                State = "Karnataka",
                PostalCode = "560038",
                Country = "India",
                AddressType = AddressType.Home,
                IsDefault = true
            });
            await db.SaveChangesAsync();
        }

        // 3. Seed Categories & Products
        if (!await db.Categories.AnyAsync())
        {
            var categories = new List<Category>
            {
                new() { Id = Guid.NewGuid(), Name = "Electronics", Slug = "electronics", Description = "Flagship laptops, tablets, and smart devices.", ImageUrl = "https://images.unsplash.com/photo-1498049794561-7780e7231661?auto=format&fit=crop&w=800&q=80", DisplayOrder = 1 },
                new() { Id = Guid.NewGuid(), Name = "Audio & Wearables", Slug = "audio-wearables", Description = "Studio headphones, earbuds, and smartwatches.", ImageUrl = "https://images.unsplash.com/photo-1505740420928-5e560c06d30e?auto=format&fit=crop&w=800&q=80", DisplayOrder = 2 },
                new() { Id = Guid.NewGuid(), Name = "Fashion & Footwear", Slug = "fashion-footwear", Description = "Minimalist apparel, sneakers, and daily essentials.", ImageUrl = "https://images.unsplash.com/photo-1441986300917-64674bd600d8?auto=format&fit=crop&w=800&q=80", DisplayOrder = 3 },
                new() { Id = Guid.NewGuid(), Name = "Home & Workspace", Slug = "home-workspace", Description = "Ergonomic desk setups, lighting, and modern living.", ImageUrl = "https://images.unsplash.com/photo-1586023492125-27b2c045efd7?auto=format&fit=crop&w=800&q=80", DisplayOrder = 4 },
                new() { Id = Guid.NewGuid(), Name = "Bags & Accessories", Slug = "bags-accessories", Description = "Leather backpacks, travel gear, and tech sleeves.", ImageUrl = "https://images.unsplash.com/photo-1553062407-98eeb64c6a62?auto=format&fit=crop&w=800&q=80", DisplayOrder = 5 }
            };
            db.Categories.AddRange(categories);
            await db.SaveChangesAsync();

            var elec = categories[0].Id;
            var audio = categories[1].Id;
            var fashion = categories[2].Id;
            var home = categories[3].Id;
            var bags = categories[4].Id;

            var products = new List<Product>
            {
                new()
                {
                    CategoryId = audio,
                    Name = "Sony WH-1000XM5 Wireless ANC Headphones",
                    Slug = "sony-wh-1000xm5-wireless-anc-headphones",
                    SKU = "AUD-SNY-XM5",
                    Brand = "Sony",
                    ShortDescription = "Industry-leading noise cancellation with 30-hour battery life.",
                    Description = "Experience pure studio clarity with dual processors controlling 8 microphones for unmatched active noise cancellation, multipoint Bluetooth 5.2 connectivity, and ultra-plush synthetic leather earcups.",
                    Price = 26990m,
                    CompareAtPrice = 34990m,
                    StockQuantity = 34,
                    LowStockThreshold = 8,
                    ImageUrl = "https://images.unsplash.com/photo-1505740420928-5e560c06d30e?auto=format&fit=crop&w=900&q=80",
                    GalleryJson = JsonSerializer.Serialize(new[]
                    {
                        "https://images.unsplash.com/photo-1505740420928-5e560c06d30e?auto=format&fit=crop&w=900&q=80",
                        "https://images.unsplash.com/photo-1583394838336-acd977736f90?auto=format&fit=crop&w=900&q=80"
                    }),
                    IsFeatured = true,
                    AverageRating = 4.8m,
                    ReviewCount = 12,
                    SoldCount = 68
                },
                new()
                {
                    CategoryId = elec,
                    Name = "MacBook Air M3 13-inch Laptop (16GB / 512GB)",
                    Slug = "macbook-air-m3-13-inch",
                    SKU = "ELC-APL-MBA3",
                    Brand = "Apple",
                    ShortDescription = "Supercharged by M3 chip with Liquid Retina display and 18-hour battery.",
                    Description = "Ultra-thin aluminum enclosure with silent fanless design, 1080p FaceTime HD camera, MagSafe 3 charging, and blazing-fast M3 neural & GPU performance.",
                    Price = 114900m,
                    CompareAtPrice = 124900m,
                    StockQuantity = 12,
                    LowStockThreshold = 5,
                    ImageUrl = "https://images.unsplash.com/photo-1517336714731-489689fd1ca8?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = true,
                    AverageRating = 4.9m,
                    ReviewCount = 19,
                    SoldCount = 41
                },
                new()
                {
                    CategoryId = audio,
                    Name = "Chronos Ultra Titanium Smartwatch",
                    Slug = "chronos-ultra-titanium-smartwatch",
                    SKU = "WRL-CHR-ULT1",
                    Brand = "Chronos",
                    ShortDescription = "Sapphire AMOLED display, dual-band GPS, and 14-day battery.",
                    Description = "Engineered for athletes and professionals alike with aerospace-grade titanium casing, ECG & SpO2 sensors, offline maps, and 100m water resistance.",
                    Price = 18499m,
                    CompareAtPrice = 22999m,
                    StockQuantity = 6,
                    LowStockThreshold = 10,
                    ImageUrl = "https://images.unsplash.com/photo-1523275335684-37898b6baf30?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = true,
                    AverageRating = 4.6m,
                    ReviewCount = 9,
                    SoldCount = 54
                },
                new()
                {
                    CategoryId = home,
                    Name = "Keychron Q1 Pro Mechanical Keyboard",
                    Slug = "keychron-q1-pro-mechanical-keyboard",
                    SKU = "HOM-KEY-Q1P",
                    Brand = "Keychron",
                    ShortDescription = "Full CNC aluminum wireless QMK/VIA custom mechanical keyboard.",
                    Description = "Hot-swappable tactile switches, double-gasket mount architecture, PBT double-shot keycaps, and seamless Mac/Windows switching via Bluetooth 5.1 or USB-C.",
                    Price = 14999m,
                    CompareAtPrice = 17999m,
                    StockQuantity = 22,
                    LowStockThreshold = 8,
                    ImageUrl = "https://images.unsplash.com/photo-1587829741301-dc798b83add3?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = true,
                    AverageRating = 4.8m,
                    ReviewCount = 15,
                    SoldCount = 39
                },
                new()
                {
                    CategoryId = fashion,
                    Name = "AeroStride Cloud Runner Sneakers",
                    Slug = "aerostride-cloud-runner-sneakers",
                    SKU = "FSH-AER-RUN2",
                    Brand = "AeroStride",
                    ShortDescription = "Breathable knit upper with nitrogen-infused responsive midsole.",
                    Description = "Built for all-day urban walking and tempo runs, featuring seamless engineered mesh, anatomical heel lock, and high-abrasion carbon rubber outsole.",
                    Price = 5499m,
                    CompareAtPrice = 6999m,
                    StockQuantity = 45,
                    LowStockThreshold = 10,
                    ImageUrl = "https://images.unsplash.com/photo-1542291026-7eec264c27ff?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = true,
                    AverageRating = 4.5m,
                    ReviewCount = 24,
                    SoldCount = 92
                },
                new()
                {
                    CategoryId = bags,
                    Name = "Nordic Craft Full-Grain Leather Backpack",
                    Slug = "nordic-craft-leather-backpack",
                    SKU = "BAG-NRD-LBP1",
                    Brand = "Nordic Craft",
                    ShortDescription = "16-inch padded laptop compartment with weather-resistant finish.",
                    Description = "Handcrafted vegetable-tanned leather backpack with YKK brass zippers, hidden passport pocket, luggage pass-through strap, and microfiber-lined tech sleeve.",
                    Price = 7990m,
                    CompareAtPrice = 9990m,
                    StockQuantity = 4,
                    LowStockThreshold = 8,
                    ImageUrl = "https://images.unsplash.com/photo-1553062407-98eeb64c6a62?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = true,
                    AverageRating = 4.7m,
                    ReviewCount = 11,
                    SoldCount = 47
                },
                new()
                {
                    CategoryId = elec,
                    Name = "Lumix Studio 4K Mirrorless Camera Kit",
                    Slug = "lumix-studio-4k-mirrorless-camera",
                    SKU = "ELC-LMX-4K1",
                    Brand = "Panasonic",
                    ShortDescription = "24.2MP full-frame sensor with 20-60mm F3.5-5.6 lens.",
                    Description = "Capture cinematic 4K 60p 10-bit video and razor-sharp stills with dual native ISO, 5-axis in-body image stabilization, and phase-hybrid autofocus.",
                    Price = 139990m,
                    CompareAtPrice = 154990m,
                    StockQuantity = 7,
                    LowStockThreshold = 5,
                    ImageUrl = "https://images.unsplash.com/photo-1516035069371-29a1b244cc32?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = false,
                    AverageRating = 4.9m,
                    ReviewCount = 8,
                    SoldCount = 14
                },
                new()
                {
                    CategoryId = home,
                    Name = "Minimalist Halo LED Architect Desk Lamp",
                    Slug = "minimalist-halo-led-desk-lamp",
                    SKU = "HOM-HAL-LMP1",
                    Brand = "LumaHome",
                    ShortDescription = "Stepless dimming, CRI 97+ daylight spectrum & wireless charging base.",
                    Description = "Sleek anodized aluminum desk lamp with touch brightness/temperature slider, glare-free asymmetric optics for monitor setups, and built-in 15W Qi pad.",
                    Price = 3499m,
                    CompareAtPrice = 4499m,
                    StockQuantity = 29,
                    LowStockThreshold = 10,
                    ImageUrl = "https://images.unsplash.com/photo-1507473885765-e6ed057f782c?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = false,
                    AverageRating = 4.4m,
                    ReviewCount = 7,
                    SoldCount = 31
                },
                new()
                {
                    CategoryId = fashion,
                    Name = "Heritage Aviator Polarized Sunglasses",
                    Slug = "heritage-aviator-polarized-sunglasses",
                    SKU = "FSH-HRT-SUN1",
                    Brand = "RayCraft",
                    ShortDescription = "UV400 polarized mineral glass lenses with ultralight steel frame.",
                    Description = "Classic silhouette crafted with anti-reflective green-tint polarized lenses, silicone nose pads, and a hard leather protective case.",
                    Price = 2999m,
                    CompareAtPrice = 3999m,
                    StockQuantity = 50,
                    LowStockThreshold = 10,
                    ImageUrl = "https://images.unsplash.com/photo-1572635196237-14b3f281503f?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = false,
                    AverageRating = 4.6m,
                    ReviewCount = 14,
                    SoldCount = 63
                },
                new()
                {
                    CategoryId = audio,
                    Name = "SoundCore Pulse Portable Bluetooth Speaker",
                    Slug = "soundcore-pulse-portable-speaker",
                    SKU = "AUD-SND-PLS1",
                    Brand = "SoundCore",
                    ShortDescription = "360-degree spatial audio, IP67 waterproof & 24-hour playtime.",
                    Description = "Dual passive bass radiators deliver punchy outdoor sound while USB-C powerbank output keeps your phone charged on weekend trips.",
                    Price = 4299m,
                    CompareAtPrice = 5499m,
                    StockQuantity = 3,
                    LowStockThreshold = 10,
                    ImageUrl = "https://images.unsplash.com/photo-1608043152269-423dbba4e7e1?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = true,
                    AverageRating = 4.5m,
                    ReviewCount = 18,
                    SoldCount = 77
                },
                new()
                {
                    CategoryId = elec,
                    Name = "ProTab 11 OLED Creative Tablet (256GB)",
                    Slug = "protab-11-oled-creative-tablet",
                    SKU = "ELC-PRT-110",
                    Brand = "NexTech",
                    ShortDescription = "120Hz Tandem OLED display with magnetic stylus support.",
                    Description = "Designed for digital illustrators and students with a razor-thin 5.3mm chassis, quad Dolby Atmos speakers, and desktop-grade multitasking.",
                    Price = 54990m,
                    CompareAtPrice = 59990m,
                    StockQuantity = 16,
                    LowStockThreshold = 6,
                    ImageUrl = "https://images.unsplash.com/photo-1544244015-0df4b3ffc6b0?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = false,
                    AverageRating = 4.7m,
                    ReviewCount = 10,
                    SoldCount = 26
                },
                new()
                {
                    CategoryId = home,
                    Name = "ErgoMesh Pro High-Back Office Chair",
                    Slug = "ergomesh-pro-office-chair",
                    SKU = "HOM-ERG-CHR1",
                    Brand = "ErgoLab",
                    ShortDescription = "Dynamic lumbar support, 4D armrests, and breathable Korean mesh.",
                    Description = "Engineered for 10+ hour coding and creative sessions with synchronized tilt tension lock, adjustable headrest, and silent rollerblade casters.",
                    Price = 21990m,
                    CompareAtPrice = 27990m,
                    StockQuantity = 9,
                    LowStockThreshold = 5,
                    ImageUrl = "https://images.unsplash.com/photo-1580480055273-228ff5388ef8?auto=format&fit=crop&w=900&q=80",
                    IsFeatured = false,
                    AverageRating = 4.8m,
                    ReviewCount = 21,
                    SoldCount = 33
                }
            };

            db.Products.AddRange(products);
            await db.SaveChangesAsync();

            // 4. Seed Coupons
            if (!await db.Coupons.AnyAsync())
            {
                db.Coupons.AddRange(
                    new Coupon
                    {
                        Code = "WELCOME10",
                        Description = "10% off on orders above INR 1,000 (max discount INR 2,000)",
                        DiscountType = DiscountType.Percentage,
                        DiscountValue = 10m,
                        MinOrderAmount = 1000m,
                        MaxDiscountAmount = 2000m,
                        UsageLimit = 500,
                        StartsAt = DateTime.UtcNow.AddDays(-7),
                        ExpiresAt = DateTime.UtcNow.AddMonths(6),
                        IsActive = true
                    },
                    new Coupon
                    {
                        Code = "FLAT500",
                        Description = "Flat INR 500 off on orders above INR 4,999",
                        DiscountType = DiscountType.FixedAmount,
                        DiscountValue = 500m,
                        MinOrderAmount = 4999m,
                        UsageLimit = 200,
                        StartsAt = DateTime.UtcNow.AddDays(-7),
                        ExpiresAt = DateTime.UtcNow.AddMonths(3),
                        IsActive = true
                    }
                );
                await db.SaveChangesAsync();
            }

            // 5. Seed Sample Historical Orders & Reviews for Analytics & Demo
            if (!await db.Orders.AnyAsync())
            {
                var addrJson = JsonSerializer.Serialize(new AddressDto
                {
                    FullName = "Priya Sharma",
                    Phone = "+91-9876543210",
                    AddressLine1 = "42 Indiranagar 100 Feet Road",
                    City = "Bengaluru",
                    State = "Karnataka",
                    PostalCode = "560038",
                    Country = "India",
                    AddressType = AddressType.Home
                });

                var sampleDates = new[]
                {
                    DateTime.UtcNow.AddMonths(-4),
                    DateTime.UtcNow.AddMonths(-3),
                    DateTime.UtcNow.AddMonths(-2),
                    DateTime.UtcNow.AddMonths(-1),
                    DateTime.UtcNow.AddDays(-10),
                    DateTime.UtcNow.AddDays(-2)
                };

                for (int i = 0; i < sampleDates.Length; i++)
                {
                    var p = products[i % products.Count];
                    var qty = (i % 2) + 1;
                    var sub = p.Price * qty;
                    var tax = Math.Round(sub * 0.18m, 2);
                    var total = sub + tax;
                    var isDelivered = i < 4;

                    var order = new Order
                    {
                        Id = Guid.NewGuid(),
                        OrderNumber = $"ORD-DEMO-{1001 + i}",
                        UserId = customerUser.Id,
                        Status = isDelivered ? OrderStatus.Delivered : (i == 4 ? OrderStatus.Shipped : OrderStatus.Confirmed),
                        PaymentStatus = OrderPaymentStatus.Paid,
                        Subtotal = sub,
                        DiscountAmount = 0m,
                        TaxAmount = tax,
                        ShippingCharge = 0m,
                        TotalAmount = total,
                        ShippingAddressJson = addrJson,
                        TrackingNumber = i <= 4 ? $"TRK{900100 + i}" : null,
                        Carrier = i <= 4 ? "BlueDart Express" : null,
                        InventoryDeducted = true,
                        CreatedAt = sampleDates[i],
                        UpdatedAt = sampleDates[i],
                        DeliveredAt = isDelivered ? sampleDates[i].AddDays(4) : null
                    };

                    order.Items.Add(new OrderItem
                    {
                        ProductId = p.Id,
                        ProductName = p.Name,
                        ProductSku = p.SKU,
                        ProductImageUrl = p.ImageUrl,
                        UnitPrice = p.Price,
                        Quantity = qty,
                        LineTotal = sub
                    });

                    order.Payments.Add(new Payment
                    {
                        OrderId = order.Id,
                        UserId = customerUser.Id,
                        Gateway = "Razorpay",
                        RazorpayOrderId = $"order_seed_{1001 + i}",
                        RazorpayPaymentId = $"pay_seed_{1001 + i}",
                        Amount = total,
                        Currency = "INR",
                        Status = PaymentRecordStatus.Captured,
                        IsMock = true,
                        CreatedAt = sampleDates[i],
                        PaidAt = sampleDates[i]
                    });

                    db.Orders.Add(order);
                }

                db.Reviews.AddRange(
                    new Review
                    {
                        ProductId = products[0].Id,
                        UserId = customerUser.Id,
                        Rating = 5,
                        Title = "Phenomenal ANC and comfort",
                        Comment = "Used these on a 6-hour flight and daily office commute. Battery lasts forever and calls are crystal clear.",
                        IsVerifiedPurchase = true,
                        IsApproved = true
                    },
                    new Review
                    {
                        ProductId = products[1].Id,
                        UserId = customerUser.Id,
                        Rating = 5,
                        Title = "Blazing fast and completely silent",
                        Comment = "Compiles .NET and React projects effortlessly without getting warm.",
                        IsVerifiedPurchase = true,
                        IsApproved = true
                    }
                );

                await db.SaveChangesAsync();
            }

            logger.LogInformation("Database seeded successfully.");
        }
    }

    /// <summary>
    /// Preserves existing SQLite databases previously created via EnsureCreatedAsync by recording
    /// the initial migration baseline before running EF Core MigrateAsync.
    /// </summary>
    private static async Task EnsureSqliteMigrationBaselineAsync(ApplicationDbContext db, ILogger logger)
    {
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose)
            await conn.OpenAsync();

        try
        {
            await using var checkHistory = conn.CreateCommand();
            checkHistory.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='__EFMigrationsHistory';";
            var hasHistory = Convert.ToInt64(await checkHistory.ExecuteScalarAsync()) > 0;
            if (hasHistory)
                return;

            await using var checkUsers = conn.CreateCommand();
            checkUsers.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Users';";
            var hasExistingSchema = Convert.ToInt64(await checkUsers.ExecuteScalarAsync()) > 0;
            if (!hasExistingSchema)
                return;

            await using var checkRefunds = conn.CreateCommand();
            checkRefunds.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='RefundTransactions';";
            var hasUpgradedSchema = Convert.ToInt64(await checkRefunds.ExecuteScalarAsync()) > 0;

            if (!hasUpgradedSchema)
            {
                await using var upgradeCmd = conn.CreateCommand();
                upgradeCmd.CommandText = """
                    ALTER TABLE "Users" ADD COLUMN "TokenVersion" INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE "Orders" ADD COLUMN "RefundedAmount" TEXT NOT NULL DEFAULT '0.0';
                    ALTER TABLE "Payments" ADD COLUMN "IsMock" INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE "Payments" ADD COLUMN "RefundedAmount" TEXT NOT NULL DEFAULT '0.0';

                    CREATE TABLE IF NOT EXISTS "RefreshTokens" (
                        "Id" TEXT NOT NULL CONSTRAINT "PK_RefreshTokens" PRIMARY KEY,
                        "UserId" TEXT NOT NULL,
                        "TokenHash" TEXT NOT NULL,
                        "JwtId" TEXT NOT NULL,
                        "ExpiresAt" TEXT NOT NULL,
                        "CreatedAt" TEXT NOT NULL,
                        "RevokedAt" TEXT NULL,
                        "ReplacedByTokenHash" TEXT NULL,
                        "RevocationReason" TEXT NULL,
                        CONSTRAINT "FK_RefreshTokens_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
                    );

                    CREATE TABLE IF NOT EXISTS "RefundTransactions" (
                        "Id" TEXT NOT NULL CONSTRAINT "PK_RefundTransactions" PRIMARY KEY,
                        "PaymentId" TEXT NOT NULL,
                        "OrderId" TEXT NOT NULL,
                        "RazorpayRefundId" TEXT NULL,
                        "Amount" TEXT NOT NULL,
                        "Currency" TEXT NOT NULL,
                        "Status" INTEGER NOT NULL,
                        "Reason" TEXT NULL,
                        "IdempotencyKey" TEXT NULL,
                        "FailureReason" TEXT NULL,
                        "RawPayloadJson" TEXT NULL,
                        "IsMock" INTEGER NOT NULL,
                        "Restocked" INTEGER NOT NULL,
                        "CreatedAt" TEXT NOT NULL,
                        "ProcessedAt" TEXT NULL,
                        CONSTRAINT "FK_RefundTransactions_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES "Orders" ("Id") ON DELETE RESTRICT,
                        CONSTRAINT "FK_RefundTransactions_Payments_PaymentId" FOREIGN KEY ("PaymentId") REFERENCES "Payments" ("Id") ON DELETE CASCADE
                    );

                    CREATE TABLE IF NOT EXISTS "RevokedTokens" (
                        "Id" TEXT NOT NULL CONSTRAINT "PK_RevokedTokens" PRIMARY KEY,
                        "Jti" TEXT NOT NULL,
                        "UserId" TEXT NOT NULL,
                        "ExpiresAt" TEXT NOT NULL,
                        "RevokedAt" TEXT NOT NULL
                    );

                    CREATE TABLE IF NOT EXISTS "WebhookEvents" (
                        "Id" TEXT NOT NULL CONSTRAINT "PK_WebhookEvents" PRIMARY KEY,
                        "EventId" TEXT NOT NULL,
                        "EventType" TEXT NOT NULL,
                        "RazorpayOrderId" TEXT NULL,
                        "RazorpayPaymentId" TEXT NULL,
                        "RazorpayRefundId" TEXT NULL,
                        "PayloadHash" TEXT NOT NULL,
                        "Status" TEXT NOT NULL,
                        "ErrorMessage" TEXT NULL,
                        "ReceivedAt" TEXT NOT NULL,
                        "ProcessedAt" TEXT NULL
                    );

                    DROP INDEX IF EXISTS "IX_Payments_OrderId";
                    CREATE INDEX IF NOT EXISTS "IX_Payments_OrderId_Status" ON "Payments" ("OrderId", "Status");
                    CREATE INDEX IF NOT EXISTS "IX_Orders_PaymentStatus" ON "Orders" ("PaymentStatus");
                    CREATE INDEX IF NOT EXISTS "IX_Orders_Status" ON "Orders" ("Status");
                    CREATE UNIQUE INDEX IF NOT EXISTS "IX_RefreshTokens_TokenHash" ON "RefreshTokens" ("TokenHash");
                    CREATE INDEX IF NOT EXISTS "IX_RefreshTokens_UserId_ExpiresAt" ON "RefreshTokens" ("UserId", "ExpiresAt");
                    CREATE UNIQUE INDEX IF NOT EXISTS "IX_RefundTransactions_IdempotencyKey" ON "RefundTransactions" ("IdempotencyKey") WHERE [IdempotencyKey] IS NOT NULL;
                    CREATE INDEX IF NOT EXISTS "IX_RefundTransactions_OrderId" ON "RefundTransactions" ("OrderId");
                    CREATE INDEX IF NOT EXISTS "IX_RefundTransactions_PaymentId_Status" ON "RefundTransactions" ("PaymentId", "Status");
                    CREATE UNIQUE INDEX IF NOT EXISTS "IX_RefundTransactions_RazorpayRefundId" ON "RefundTransactions" ("RazorpayRefundId") WHERE [RazorpayRefundId] IS NOT NULL;
                    CREATE INDEX IF NOT EXISTS "IX_RevokedTokens_ExpiresAt" ON "RevokedTokens" ("ExpiresAt");
                    CREATE UNIQUE INDEX IF NOT EXISTS "IX_RevokedTokens_Jti" ON "RevokedTokens" ("Jti");
                    CREATE UNIQUE INDEX IF NOT EXISTS "IX_WebhookEvents_EventId" ON "WebhookEvents" ("EventId");
                    CREATE INDEX IF NOT EXISTS "IX_WebhookEvents_EventType_ReceivedAt" ON "WebhookEvents" ("EventType", "ReceivedAt");
                    CREATE INDEX IF NOT EXISTS "IX_WebhookEvents_RazorpayOrderId" ON "WebhookEvents" ("RazorpayOrderId");
                    """;
                await upgradeCmd.ExecuteNonQueryAsync();
            }

            await using var createHistory = conn.CreateCommand();
            createHistory.CommandText = """
                CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
                    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                    "ProductVersion" TEXT NOT NULL
                );
                INSERT OR IGNORE INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
                VALUES ('20261211172145_SqliteInitial', '10.0.0');
                """;
            await createHistory.ExecuteNonQueryAsync();
            logger.LogInformation("Upgraded legacy SQLite database and recorded EF Core migration history.");
        }
        finally
        {
            if (shouldClose)
                await conn.CloseAsync();
        }
    }
}
