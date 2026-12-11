using System.Net;
using System.Net.Http.Json;
using EcommerceApi.DTOs.Cart;
using EcommerceApi.DTOs.Coupons;
using EcommerceApi.DTOs.Orders;
using EcommerceApi.DTOs.Products;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EcommerceApi.Tests;

public class ProductCartCheckoutTests
{
    [Fact]
    public async Task Products_CreateUpdateInvalidAndOutOfStock()
    {
        using var factory = new TestWebApplicationFactory();
        var anonClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var adminAuth = await TestApiHelpers.LoginAdminAsync(anonClient);
        var adminClient = factory.CreateBearerClient(adminAuth.Token);
        var catId = await TestApiHelpers.GetFirstCategoryIdAsync(anonClient);

        // Create
        var created = await TestApiHelpers.CreateProductAsync(adminClient, catId, price: 2000m, stock: 5, name: "Mechanical Keyboard");
        Assert.Equal(2000m, created.Price);
        Assert.Equal(5, created.StockQuantity);

        // Update
        var updateRes = await adminClient.PutAsJsonAsync($"/api/admin/products/{created.Id}", new UpsertProductRequest
        {
            CategoryId = catId,
            Name = "Mechanical Keyboard Pro",
            SKU = created.SKU,
            Description = "Updated mechanical keyboard",
            Price = 2499m,
            StockQuantity = 0,
            LowStockThreshold = 2,
            IsActive = true
        });
        updateRes.EnsureSuccessStatusCode();
        var updated = await updateRes.Content.ReadFromJsonAsync<ProductDto>(TestApiHelpers.JsonOptions);
        Assert.Equal(2499m, updated!.Price);
        Assert.Equal(0, updated.StockQuantity);

        // Invalid product data -> 400
        var invalidRes = await adminClient.PostAsJsonAsync("/api/admin/products", new UpsertProductRequest
        {
            CategoryId = catId,
            Name = "",
            SKU = "BAD-SKU",
            Description = "Invalid price",
            Price = -50m,
            StockQuantity = -1
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidRes.StatusCode);

        // Out-of-stock product rejected on AddToCart
        var cust = await TestApiHelpers.RegisterCustomerAsync(anonClient, "oos@nexcart.test");
        var custClient = factory.CreateBearerClient(cust.Token);
        var addOos = await custClient.PostAsJsonAsync("/api/cart/items", new AddToCartRequest
        {
            ProductId = created.Id,
            Quantity = 1
        });
        Assert.Equal(HttpStatusCode.BadRequest, addOos.StatusCode);
    }

    [Fact]
    public async Task CartAndCheckout_OperationsServerPricingCouponAndStockValidation()
    {
        using var factory = new TestWebApplicationFactory();
        var anonClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var adminAuth = await TestApiHelpers.LoginAdminAsync(anonClient);
        var adminClient = factory.CreateBearerClient(adminAuth.Token);
        var catId = await TestApiHelpers.GetFirstCategoryIdAsync(anonClient);

        var product = await TestApiHelpers.CreateProductAsync(adminClient, catId, price: 1500m, stock: 3, name: "Studio Mic");

        var cust = await TestApiHelpers.RegisterCustomerAsync(anonClient, "cart@nexcart.test");
        var custClient = factory.CreateBearerClient(cust.Token);

        // Invalid quantity -> 400
        var badQtyRes = await custClient.PostAsJsonAsync("/api/cart/items", new AddToCartRequest
        {
            ProductId = product.Id,
            Quantity = 0
        });
        Assert.Equal(HttpStatusCode.BadRequest, badQtyRes.StatusCode);

        // Add 2 units
        var addRes = await custClient.PostAsJsonAsync("/api/cart/items", new AddToCartRequest
        {
            ProductId = product.Id,
            Quantity = 2
        });
        addRes.EnsureSuccessStatusCode();
        var cart = await addRes.Content.ReadFromJsonAsync<CartDto>(TestApiHelpers.JsonOptions);
        Assert.Single(cart!.Items);
        Assert.Equal(3000m, cart.Subtotal);

        var itemId = cart.Items[0].Id;

        // Update exceeding stock -> 400
        var exceedRes = await custClient.PutAsJsonAsync($"/api/cart/items/{itemId}", new UpdateCartItemRequest { Quantity = 5 });
        Assert.Equal(HttpStatusCode.BadRequest, exceedRes.StatusCode);

        // Update to 1
        var updRes = await custClient.PutAsJsonAsync($"/api/cart/items/{itemId}", new UpdateCartItemRequest { Quantity = 1 });
        updRes.EnsureSuccessStatusCode();
        cart = await updRes.Content.ReadFromJsonAsync<CartDto>(TestApiHelpers.JsonOptions);
        Assert.Equal(1500m, cart!.Subtotal);

        // Coupon validation
        var badCoupon = await custClient.PostAsJsonAsync("/api/coupons/validate", new ValidateCouponRequest
        {
            Code = "INVALID99",
            OrderSubtotal = 1500m
        });
        var badCouponResult = await badCoupon.Content.ReadFromJsonAsync<ValidateCouponResponse>(TestApiHelpers.JsonOptions);
        Assert.False(badCouponResult!.IsValid);

        var applyCouponRes = await custClient.PostAsJsonAsync("/api/cart/apply-coupon", new ApplyCouponRequest
        {
            Code = "WELCOME10"
        });
        applyCouponRes.EnsureSuccessStatusCode();
        cart = await applyCouponRes.Content.ReadFromJsonAsync<CartDto>(TestApiHelpers.JsonOptions);
        Assert.Equal(150m, cart!.DiscountAmount);

        // Checkout computes server-side prices: subtotal 1500, discount 150, taxable 1350, tax 18% = 243, shipping 0 (>= 999) => 1593
        var checkoutRes = await custClient.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest
        {
            ShippingAddress = new()
            {
                FullName = "Cart Buyer",
                Phone = "+91-9888877777",
                AddressLine1 = "12 MG Road",
                City = "Bengaluru",
                State = "KA",
                PostalCode = "560001",
                Country = "India"
            }
        });
        checkoutRes.EnsureSuccessStatusCode();
        var order = await checkoutRes.Content.ReadFromJsonAsync<OrderDto>(TestApiHelpers.JsonOptions);
        Assert.Equal(1500m, order!.Subtotal);
        Assert.Equal(150m, order.DiscountAmount);
        Assert.Equal(243m, order.TaxAmount);
        Assert.Equal(1593m, order.TotalAmount);

        // Even if admin updates product price later, existing order preserves original unit price
        await adminClient.PutAsJsonAsync($"/api/admin/products/{product.Id}", new UpsertProductRequest
        {
            CategoryId = catId,
            Name = product.Name,
            SKU = product.SKU,
            Description = product.Description,
            Price = 5000m,
            StockQuantity = 3,
            IsActive = true
        });
        var reloadedOrder = await custClient.GetFromJsonAsync<OrderDto>($"/api/orders/{order.Id}", TestApiHelpers.JsonOptions);
        Assert.Equal(1500m, reloadedOrder!.Items[0].UnitPrice);

        // Insufficient stock at checkout: add 2 units while stock is 3, then admin lowers stock to 1
        var addAgain = await custClient.PostAsJsonAsync("/api/cart/items", new AddToCartRequest
        {
            ProductId = product.Id,
            Quantity = 2
        });
        addAgain.EnsureSuccessStatusCode();
        await adminClient.PatchAsJsonAsync($"/api/admin/inventory/{product.Id}", new UpdateInventoryRequest { StockQuantity = 1 });

        var failCheckout = await custClient.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest
        {
            ShippingAddress = new()
            {
                FullName = "Cart Buyer",
                Phone = "+91-9888877777",
                AddressLine1 = "12 MG Road",
                City = "Bengaluru",
                State = "KA",
                PostalCode = "560001",
                Country = "India"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, failCheckout.StatusCode);

        // Remove item works
        var currentCart = await custClient.GetFromJsonAsync<CartDto>("/api/cart", TestApiHelpers.JsonOptions);
        var delRes = await custClient.DeleteAsync($"/api/cart/items/{currentCart!.Items[0].Id}");
        delRes.EnsureSuccessStatusCode();
        var afterDel = await delRes.Content.ReadFromJsonAsync<CartDto>(TestApiHelpers.JsonOptions);
        Assert.Empty(afterDel!.Items);
    }
}
