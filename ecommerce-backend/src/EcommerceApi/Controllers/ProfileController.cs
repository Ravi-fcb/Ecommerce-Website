using EcommerceApi.Configuration;
using EcommerceApi.DTOs.Auth;
using EcommerceApi.DTOs.Common;
using EcommerceApi.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ProfileController : ControllerBase
{
    private readonly IAuthService _authService;

    public ProfileController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPut]
    public async Task<ActionResult<UserDto>> UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        return Ok(await _authService.UpdateProfileAsync(User.GetUserId(), request));
    }

    [HttpPut("password")]
    public async Task<ActionResult<ApiMessageResponse>> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        await _authService.ChangePasswordAsync(User.GetUserId(), request);
        return Ok(new ApiMessageResponse { Message = "Password updated successfully." });
    }
}
