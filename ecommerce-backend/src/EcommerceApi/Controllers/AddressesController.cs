using EcommerceApi.Configuration;
using EcommerceApi.DTOs.Addresses;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class AddressesController : ControllerBase
{
    private readonly IAddressService _addressService;

    public AddressesController(IAddressService addressService)
    {
        _addressService = addressService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AddressDto>>> GetAddresses()
    {
        return Ok(await _addressService.GetUserAddressesAsync(User.GetUserId()));
    }

    [HttpPost]
    public async Task<ActionResult<AddressDto>> CreateAddress([FromBody] UpsertAddressRequest request)
    {
        var created = await _addressService.CreateAddressAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetAddresses), created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AddressDto>> UpdateAddress(Guid id, [FromBody] UpsertAddressRequest request)
    {
        return Ok(await _addressService.UpdateAddressAsync(User.GetUserId(), id, request));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAddress(Guid id)
    {
        await _addressService.DeleteAddressAsync(User.GetUserId(), id);
        return NoContent();
    }
}
