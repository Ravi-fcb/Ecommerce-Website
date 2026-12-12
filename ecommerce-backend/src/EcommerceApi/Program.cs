using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using EcommerceApi.Configuration;
using EcommerceApi.Controllers;
using EcommerceApi.Data;
using EcommerceApi.Interfaces;
using EcommerceApi.Middleware;
using EcommerceApi.Models;
using EcommerceApi.Repositories;
using EcommerceApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Bind strongly typed configuration sections (environment variables override appsettings)
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));
builder.Services.Configure<RazorpaySettings>(builder.Configuration.GetSection(RazorpaySettings.SectionName));
builder.Services.Configure<StoreSettings>(builder.Configuration.GetSection(StoreSettings.SectionName));
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection(EmailSettings.SectionName));

var razorpaySettings = builder.Configuration.GetSection(RazorpaySettings.SectionName).Get<RazorpaySettings>() ?? new RazorpaySettings();
if (!builder.Environment.IsDevelopment() && razorpaySettings.AllowMockWhenUnconfigured)
{
    throw new InvalidOperationException("Razorpay:AllowMockWhenUnconfigured must be false in non-development environments.");
}

// Configure Database Provider (SqlServer primary, Sqlite optional local fallback)
var dbProvider = builder.Configuration["Database:Provider"] ?? "SqlServer";
if (string.Equals(dbProvider, "Sqlite", StringComparison.OrdinalIgnoreCase))
{
    var sqliteConn = builder.Configuration.GetConnectionString("SqliteConnection")
                     ?? "Data Source=ecommerce_dev.db";
    builder.Services.AddDbContext<ApplicationDbContext, SqliteApplicationDbContext>(options =>
        options.UseSqlite(sqliteConn));
}
else
{
    var sqlServerConn = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(sqlServerConn))
        throw new InvalidOperationException("SQL Server DefaultConnection string is missing.");

    if (!builder.Environment.IsDevelopment() &&
        (sqlServerConn.Contains("YourStrong@Password123", StringComparison.Ordinal) ||
         sqlServerConn.Contains("<SET_", StringComparison.OrdinalIgnoreCase)))
    {
        throw new InvalidOperationException("Default placeholder SQL Server credentials cannot be used in non-development environments.");
    }

    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseSqlServer(sqlServerConn, sql => sql.EnableRetryOnFailure(3)));
}

// Configure ASP.NET Core Identity with Account Lockout protection
builder.Services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.User.RequireUniqueEmail = true;

    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// Configure JWT Authentication (supports HttpOnly cookies + Authorization Bearer header)
var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
var envJwtKey = Environment.GetEnvironmentVariable("JWT_SECRET_KEY");
var jwtKey = !string.IsNullOrWhiteSpace(envJwtKey) ? envJwtKey : jwtSettings.Key;

if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
{
    throw new InvalidOperationException("JWT signing key must be configured (via JWT_SECRET_KEY or Jwt:Key) and at least 32 characters long.");
}

if (!builder.Environment.IsDevelopment() &&
    (jwtKey.Contains("DEV_ONLY", StringComparison.OrdinalIgnoreCase) ||
     jwtKey.Contains("CHANGE_THIS", StringComparison.OrdinalIgnoreCase) ||
     jwtKey.Contains("replace-with", StringComparison.OrdinalIgnoreCase) ||
     jwtKey.Contains("placeholder", StringComparison.OrdinalIgnoreCase)))
{
    throw new InvalidOperationException("Unsafe placeholder or development JWT signing key cannot be used in non-development environments.");
}

jwtSettings.Key = jwtKey;
builder.Services.Configure<JwtSettings>(opts =>
{
    opts.Key = jwtKey;
    opts.Issuer = jwtSettings.Issuer;
    opts.Audience = jwtSettings.Audience;
    opts.ExpirationMinutes = jwtSettings.ExpirationMinutes;
    opts.RefreshTokenDays = jwtSettings.RefreshTokenDays;
});

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
    options.SaveToken = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromSeconds(30)
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (string.IsNullOrEmpty(context.Token) &&
                context.Request.Cookies.TryGetValue(AuthController.AccessTokenCookieName, out var cookieToken))
            {
                context.Token = cookieToken;
            }
            return Task.CompletedTask;
        },
        OnTokenValidated = async context =>
        {
            var principal = context.Principal;
            var userIdRaw = principal?.FindFirstValue(ClaimTypes.NameIdentifier)
                            ?? principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);

            if (!Guid.TryParse(userIdRaw, out var userId))
            {
                context.Fail("Invalid user identifier in token.");
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
            var jti = principal?.FindFirstValue(JwtRegisteredClaimNames.Jti);
            if (!string.IsNullOrWhiteSpace(jti) &&
                await db.RevokedTokens.AsNoTracking().AnyAsync(rt => rt.Jti == jti))
            {
                context.Fail("Token has been revoked.");
                return;
            }

            var userState = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.IsActive, u.TokenVersion })
                .FirstOrDefaultAsync();

            if (userState == null || !userState.IsActive)
            {
                context.Fail("Account is inactive or unavailable.");
                return;
            }

            var verClaim = principal?.FindFirstValue("ver");
            if (!int.TryParse(verClaim, out var tokenVersion) || tokenVersion != userState.TokenVersion)
            {
                context.Fail("Token version is no longer valid.");
            }
        }
    };
});

// Rate Limiting for authentication endpoints
var authPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:AuthPermitLimit") ?? 20;
var authWindowSeconds = builder.Configuration.GetValue<int?>("RateLimiting:AuthWindowSeconds") ?? 60;
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.Response.ContentType = "application/json";
        await ctx.HttpContext.Response.WriteAsync(
            "{\"status\":429,\"title\":\"Too many requests\",\"message\":\"Too many authentication attempts. Please wait and try again.\"}",
            ct);
    };

    options.AddPolicy("AuthPolicy", httpContext =>
    {
        var clientKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            clientKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, authPermitLimit),
                Window = TimeSpan.FromSeconds(Math.Max(1, authWindowSeconds)),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });
});

// Register Repositories & Application Services
builder.Services.AddHttpClient("Razorpay");
builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
builder.Services.AddScoped<IRazorpayGatewayClient, RazorpayGatewayClient>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<ICouponService, CouponService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<IAdminAnalyticsService, AdminAnalyticsService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IFileStorageService, FileStorageService>();

// Forwarded headers for Azure App Service / reverse-proxy TLS termination
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Configure CORS (supports array keys Cors__AllowedOrigins__0 or comma-separated Cors__AllowedOrigins)
var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
if (configuredOrigins == null || configuredOrigins.Length == 0)
{
    var rawOrigins = builder.Configuration["Cors:AllowedOrigins"];
    if (!string.IsNullOrWhiteSpace(rawOrigins))
    {
        configuredOrigins = rawOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}

var allowedOrigins = (configuredOrigins ?? (builder.Environment.IsDevelopment()
        ? new[] { "http://localhost:5173", "http://localhost:3000" }
        : Array.Empty<string>()))
    .Where(o => !string.IsNullOrWhiteSpace(o))
    .Select(o => o.Trim().TrimEnd('/'))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

if (!builder.Environment.IsDevelopment() && allowedOrigins.Length == 0)
{
    throw new InvalidOperationException("At least one allowed frontend origin must be configured via Cors:AllowedOrigins in non-development environments.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendCors", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .WithExposedHeaders("X-CSRF-TOKEN");
    });
});

builder.Services.AddControllers()
    .AddJsonOptions(opts =>
    {
        opts.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "NexCart E-Commerce API",
        Version = "v1",
        Description = "ASP.NET Core 10 REST API for Full-Stack E-Commerce Management System"
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT token as: Bearer {your_token}"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors("FrontendCors");
app.UseRateLimiter();
app.UseStaticFiles();

app.UseAuthentication();
app.UseMiddleware<CsrfValidationMiddleware>();
app.UseAuthorization();

app.MapControllers();

// Health check endpoint (verifies database connectivity)
app.MapGet("/api/health", async (ApplicationDbContext db) =>
{
    bool dbHealthy;
    try
    {
        dbHealthy = await db.Database.CanConnectAsync();
    }
    catch
    {
        dbHealthy = false;
    }

    var payload = new
    {
        status = dbHealthy ? "Healthy" : "Unhealthy",
        timestamp = DateTime.UtcNow,
        databaseProvider = dbProvider
    };
    return dbHealthy
        ? Results.Ok(payload)
        : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

await DbInitializer.SeedAsync(app.Services);

app.Run();

public partial class Program { }
