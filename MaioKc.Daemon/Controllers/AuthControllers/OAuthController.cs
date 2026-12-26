using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MaioKc.SDK.Models;
using MaioKc.Daemon.Services;

namespace MaioKc.Daemon.Controllers.AuthControllers;

/// <summary>
/// OAuth 登录/绑定已整体移除，仅保留登录页需要的通行密钥探测状态接口。
/// </summary>
[ApiController]
[Route("api/auth/oauth")]
public class OAuthController : ControllerBase
{
    [HttpGet("status")]
    [AllowAnonymous]
    public IActionResult GetOAuthConfigStatus()
    {
        return Ok(new ApiResponse<object>
        {
            Code = 200,
            Message = "",
            Data = new
            {
                allowOAuth = false,
                allowPasskey = AccountSecurityService.HasPasskeysForSite(Request)
            }
        });
    }
}
