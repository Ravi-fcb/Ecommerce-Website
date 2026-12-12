using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using EcommerceApi.DTOs.Auth;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.DTOs.Products;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;

namespace EcommerceApi.Tests;

public class AuthAndSecurityTests
{
    [Fact]
    public async Task Register_Login_CookieAndCsrf_And_LogoutRevokesTokens()
    {
        using var factory = new TestWebApplicationFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        // 1. Register
        var regResponse = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            FullName = "Alice Tester",
            Email = "alice@nexcart.test",
            PhoneNumber = "+91-9000011111",
            Password = "Password@123"
        });
        Assert.Equal(HttpStatusCode.Created, regResponse.StatusCode);

        var auth = await regResponse.Content.ReadFromJsonAsync<AuthResponse>(TestApiHelpers.JsonOptions);
        Assert.NotNull(auth);
        Assert.Equal("Customer", auth!.User.Role);
        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.False(string.IsNullOrWhiteSpace(auth.RefreshToken));

        // Verify HttpOnly cookies & XSRF-TOKEN cookie were issued
        var setCookies = regResponse.Headers.GetValues("Set-Cookie").ToList();
        Assert.Contains(setCookies, c => c.StartsWith("nexcart_access=") && c.Contains("HttpOnly", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(setCookies, c => c.StartsWith("nexcart_refresh=") && c.Contains("HttpOnly", StringComparison.OrdinalIgnoreCase));
        var xsrfCookie = setCookies.First(c => c.StartsWith("XSRF-TOKEN="));
        var xsrfValue = xsrfCookie.Split(';')[0].Split('=')[1];

        // 2. Cookie-authenticated unsafe request WITHOUT X-XSRF-TOKEN header must fail with 403
        var noCsrfRes = await client.PutAsJsonAsync("/api/profile", new UpdateProfileRequest
        {
            FullName = "Alice Updated"
        });
        Assert.Equal(HttpStatusCode.Forbidden, noCsrfRes.StatusCode);

        // 3. With X-XSRF-TOKEN header, cookie-authenticated request succeeds
        var reqWithCsrf = new HttpRequestMessage(HttpMethod.Put, "/api/profile")
        {
            Content = JsonContent.Create(new UpdateProfileRequest { FullName = "Alice Updated" })
        };
        reqWithCsrf.Headers.Add("X-XSRF-TOKEN", xsrfValue);
        var okRes = await client.SendAsync(reqWithCsrf);
        Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);

        // 4. Logout revokes both access token JTI and refresh token
        var logoutReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logoutReq.Headers.Add("X-XSRF-TOKEN", xsrfValue);
        var logoutRes = await client.SendAsync(logoutReq);
        Assert.Equal(HttpStatusCode.OK, logoutRes.StatusCode);

        // Reusing revoked bearer token must fail 401
        var bearerClient = factory.CreateBearerClient(auth.Token);
        var meAfterLogout = await bearerClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfterLogout.StatusCode);

        // Reusing revoked refresh token must fail 401
        var refreshRes = await bearerClient.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest
        {
            RefreshToken = auth.RefreshToken
        });
        Assert.Equal(HttpStatusCode.Unauthorized, refreshRes.StatusCode);
    }

    [Fact]
    public async Task Login_InvalidCredentials_And_AccountLockout()
    {
        using var factory = new TestWebApplicationFactory(authPermitLimit: 100);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        await TestApiHelpers.RegisterCustomerAsync(client, "lockout@nexcart.test", "Password@123");

        for (int i = 0; i < 5; i++)
        {
            var badRes = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
            {
                Email = "lockout@nexcart.test",
                Password = "WrongPassword@999"
            });
            Assert.Equal(HttpStatusCode.Unauthorized, badRes.StatusCode);
        }

        // 6th attempt even with CORRECT password must be locked out
        var lockedRes = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "lockout@nexcart.test",
            Password = "Password@123"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, lockedRes.StatusCode);
        var body = await lockedRes.Content.ReadAsStringAsync();
        Assert.Contains("locked", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RefreshTokenRotation_And_ReuseDetection()
    {
        using var factory = new TestWebApplicationFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var auth1 = await TestApiHelpers.RegisterCustomerAsync(client, "rotate@nexcart.test", "Password@123");

        var refreshRes = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest
        {
            RefreshToken = auth1.RefreshToken
        });
        Assert.Equal(HttpStatusCode.OK, refreshRes.StatusCode);
        var auth2 = await refreshRes.Content.ReadFromJsonAsync<AuthResponse>(TestApiHelpers.JsonOptions);
        Assert.NotNull(auth2);
        Assert.NotEqual(auth1.RefreshToken, auth2!.RefreshToken);

        // Reuse old rotated token -> triggers reuse detection and revokes auth2's refresh token too
        var reuseRes = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest
        {
            RefreshToken = auth1.RefreshToken
        });
        Assert.Equal(HttpStatusCode.Unauthorized, reuseRes.StatusCode);

        var secondRefreshRes = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest
        {
            RefreshToken = auth2.RefreshToken
        });
        Assert.Equal(HttpStatusCode.Unauthorized, secondRefreshRes.StatusCode);
    }

    [Fact]
    public async Task ExpiredToken_IsRejected()
    {
        using var factory = new TestWebApplicationFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var auth = await TestApiHelpers.RegisterCustomerAsync(client, "expired@nexcart.test", "Password@123");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestWebApplicationFactory.TestJwtKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expiredJwt = new JwtSecurityToken(
            issuer: "EcommerceApi",
            audience: "EcommerceFrontend",
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, auth.User.Id.ToString()),
                new Claim(ClaimTypes.NameIdentifier, auth.User.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                new Claim("ver", "0"),
                new Claim(ClaimTypes.Role, "Customer")
            },
            notBefore: DateTime.UtcNow.AddMinutes(-10),
            expires: DateTime.UtcNow.AddMinutes(-2),
            signingCredentials: creds);

        var tokenStr = new JwtSecurityTokenHandler().WriteToken(expiredJwt);
        var expiredClient = factory.CreateBearerClient(tokenStr);

        var res = await expiredClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task RateLimiting_Returns429_WhenAuthLimitExceeded()
    {
        using var factory = new TestWebApplicationFactory(authPermitLimit: 3);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        for (int i = 0; i < 3; i++)
        {
            await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
            {
                Email = "nobody@nexcart.test",
                Password = "Password@123"
            });
        }

        var limitedRes = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "nobody@nexcart.test",
            Password = "Password@123"
        });
        Assert.Equal(HttpStatusCode.TooManyRequests, limitedRes.StatusCode);
    }

    [Fact]
    public async Task Authorization_BlocksCustomerFromAdminAndOtherCustomerOrders()
    {
        using var factory = new TestWebApplicationFactory();
        var anonClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var adminAuth = await TestApiHelpers.LoginAdminAsync(anonClient);
        var adminClient = factory.CreateBearerClient(adminAuth.Token);
        var catId = await TestApiHelpers.GetFirstCategoryIdAsync(anonClient);
        var product = await TestApiHelpers.CreateProductAsync(adminClient, catId, 1200m, 5);

        var cust1 = await TestApiHelpers.RegisterCustomerAsync(anonClient, "c1@nexcart.test");
        var cust2 = await TestApiHelpers.RegisterCustomerAsync(anonClient, "c2@nexcart.test");
        var cust1Client = factory.CreateBearerClient(cust1.Token);
        var cust2Client = factory.CreateBearerClient(cust2.Token);

        // Customer cannot access admin endpoints -> 403
        var adminCheck = await cust1Client.GetAsync("/api/admin/orders");
        Assert.Equal(HttpStatusCode.Forbidden, adminCheck.StatusCode);

        // Customer 1 creates an order
        await cust1Client.PostAsJsonAsync("/api/cart/items", new { productId = product.Id, quantity = 1 });
        var orderRes = await cust1Client.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest
        {
            ShippingAddress = new()
            {
                FullName = "Customer One",
                Phone = "+91-9876543210",
                AddressLine1 = "101 Main St",
                City = "Bengaluru",
                State = "KA",
                PostalCode = "560001",
                Country = "India"
            }
        });
        orderRes.EnsureSuccessStatusCode();
        var order = await orderRes.Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions);

        // Customer 2 cannot read or cancel Customer 1's order -> 404
        var getOtherRes = await cust2Client.GetAsync($"/api/orders/{order!.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getOtherRes.StatusCode);

        var cancelOtherRes = await cust2Client.PostAsJsonAsync($"/api/orders/{order.Id}/cancel", new CancelOrderRequest());
        Assert.Equal(HttpStatusCode.NotFound, cancelOtherRes.StatusCode);
    }

    [Fact]
    public async Task FileUpload_RejectsFakeImageSignature()
    {
        using var factory = new TestWebApplicationFactory();
        var anonClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var adminAuth = await TestApiHelpers.LoginAdminAsync(anonClient);
        var adminClient = factory.CreateBearerClient(adminAuth.Token);

        using var content = new MultipartFormDataContent();
        var fakePngBytes = Encoding.UTF8.GetBytes("<script>alert(1)</script>");
        var fileContent = new ByteArrayContent(fakePngBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(fileContent, "file", "evil.png");

        var res = await adminClient.PostAsync("/api/admin/products/upload-image", content);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public void ProductionStartupValidation_RejectsUnsafeMockOrPlaceholderSecrets()
    {
        using var unsafeMockFactory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b =>
            {
                b.UseEnvironment("Production");
                b.UseSetting("Database:Provider", "Sqlite");
                b.UseSetting("ConnectionStrings:SqliteConnection", "Data Source=:memory:");
                b.UseSetting("Jwt:Key", "PROD_SECRET_KEY_WITH_MORE_THAN_32_CHARS_XYZ_12345");
                b.UseSetting("Razorpay:AllowMockWhenUnconfigured", "true");
            });

        var ex1 = Assert.ThrowsAny<Exception>(() => unsafeMockFactory.CreateClient());
        Assert.Contains("AllowMockWhenUnconfigured", ex1.ToString());

        using var placeholderJwtFactory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b =>
            {
                b.UseEnvironment("Production");
                b.UseSetting("Database:Provider", "Sqlite");
                b.UseSetting("ConnectionStrings:SqliteConnection", "Data Source=:memory:");
                b.UseSetting("Jwt:Key", "DEV_ONLY_LOCAL_JWT_SIGNING_KEY_MINIMUM_32_BYTES_NEXCART_2026");
                b.UseSetting("Razorpay:AllowMockWhenUnconfigured", "false");
            });

        var ex2 = Assert.ThrowsAny<Exception>(() => placeholderJwtFactory.CreateClient());
        Assert.Contains("JWT signing key", ex2.ToString());

        using var missingCorsFactory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b =>
            {
                b.UseEnvironment("Production");
                b.UseSetting("Database:Provider", "Sqlite");
                b.UseSetting("ConnectionStrings:SqliteConnection", "Data Source=:memory:");
                b.UseSetting("Jwt:Key", "PROD_SECRET_KEY_WITH_MORE_THAN_32_CHARS_XYZ_12345");
                b.UseSetting("Razorpay:AllowMockWhenUnconfigured", "false");
            });

        var ex3 = Assert.ThrowsAny<Exception>(() => missingCorsFactory.CreateClient());
        Assert.Contains("Cors:AllowedOrigins", ex3.ToString());
    }

    [Fact]
    public async Task CrossOriginCsrfHeader_And_HealthCheck_WorkCorrectly()
    {
        using var factory = new TestWebApplicationFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        var csrfReq = new HttpRequestMessage(HttpMethod.Get, "/api/auth/csrf");
        csrfReq.Headers.Add("Origin", "http://localhost:5173");
        var csrfRes = await client.SendAsync(csrfReq);
        Assert.Equal(HttpStatusCode.OK, csrfRes.StatusCode);

        Assert.True(csrfRes.Headers.TryGetValues("X-CSRF-TOKEN", out var csrfHeaderValues));
        var headerToken = csrfHeaderValues.FirstOrDefault();
        Assert.False(string.IsNullOrWhiteSpace(headerToken));

        Assert.True(csrfRes.Headers.TryGetValues("Access-Control-Expose-Headers", out var exposedHeaders));
        Assert.Contains(exposedHeaders, h => h.Contains("X-CSRF-TOKEN", StringComparison.OrdinalIgnoreCase));

        var healthRes = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, healthRes.StatusCode);
        var healthJson = await healthRes.Content.ReadAsStringAsync();
        Assert.Contains("Healthy", healthJson);
    }
}
