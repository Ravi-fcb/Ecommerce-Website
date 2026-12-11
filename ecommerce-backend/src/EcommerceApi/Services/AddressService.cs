using EcommerceApi.Data;
using EcommerceApi.DTOs.Addresses;
using EcommerceApi.Interfaces;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Services;

public class AddressService : IAddressService
{
    private readonly ApplicationDbContext _db;

    public AddressService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<AddressDto>> GetUserAddressesAsync(Guid userId)
    {
        return await _db.Addresses
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => MapAddress(a))
            .ToListAsync();
    }

    public async Task<AddressDto> CreateAddressAsync(Guid userId, UpsertAddressRequest request)
    {
        var hasAny = await _db.Addresses.AnyAsync(a => a.UserId == userId);
        var setAsDefault = request.IsDefault || !hasAny;

        if (setAsDefault)
        {
            await ClearDefaultAsync(userId);
        }

        var address = new Address
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            FullName = request.FullName.Trim(),
            Phone = request.Phone.Trim(),
            AddressLine1 = request.AddressLine1.Trim(),
            AddressLine2 = request.AddressLine2?.Trim(),
            City = request.City.Trim(),
            State = request.State.Trim(),
            PostalCode = request.PostalCode.Trim(),
            Country = request.Country.Trim(),
            AddressType = request.AddressType,
            IsDefault = setAsDefault,
            CreatedAt = DateTime.UtcNow
        };

        _db.Addresses.Add(address);
        await _db.SaveChangesAsync();
        return MapAddress(address);
    }

    public async Task<AddressDto> UpdateAddressAsync(Guid userId, Guid addressId, UpsertAddressRequest request)
    {
        var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId)
            ?? throw new KeyNotFoundException("Address not found.");

        if (request.IsDefault && !address.IsDefault)
        {
            await ClearDefaultAsync(userId);
        }

        address.FullName = request.FullName.Trim();
        address.Phone = request.Phone.Trim();
        address.AddressLine1 = request.AddressLine1.Trim();
        address.AddressLine2 = request.AddressLine2?.Trim();
        address.City = request.City.Trim();
        address.State = request.State.Trim();
        address.PostalCode = request.PostalCode.Trim();
        address.Country = request.Country.Trim();
        address.AddressType = request.AddressType;
        address.IsDefault = request.IsDefault || address.IsDefault;

        await _db.SaveChangesAsync();
        return MapAddress(address);
    }

    public async Task DeleteAddressAsync(Guid userId, Guid addressId)
    {
        var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId)
            ?? throw new KeyNotFoundException("Address not found.");

        var wasDefault = address.IsDefault;
        _db.Addresses.Remove(address);
        await _db.SaveChangesAsync();

        if (wasDefault)
        {
            var next = await _db.Addresses
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync();
            if (next != null)
            {
                next.IsDefault = true;
                await _db.SaveChangesAsync();
            }
        }
    }

    private async Task ClearDefaultAsync(Guid userId)
    {
        var existingDefaults = await _db.Addresses
            .Where(a => a.UserId == userId && a.IsDefault)
            .ToListAsync();
        foreach (var addr in existingDefaults)
        {
            addr.IsDefault = false;
        }
    }

    public static AddressDto MapAddress(Address a) => new()
    {
        Id = a.Id,
        FullName = a.FullName,
        Phone = a.Phone,
        AddressLine1 = a.AddressLine1,
        AddressLine2 = a.AddressLine2,
        City = a.City,
        State = a.State,
        PostalCode = a.PostalCode,
        Country = a.Country,
        AddressType = a.AddressType,
        IsDefault = a.IsDefault
    };
}
