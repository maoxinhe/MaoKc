using Downloader;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MaioKc.Daemon.Utils;
using MaioKc.Daemon.Utils.ConfigUtils;
using Newtonsoft.Json.Linq;
using System.Net;
using MaioKc.SDK.Models;
using MaioKc.Daemon.Services;

using Microsoft.Extensions.Caching.Memory;

namespace MaioKc.Daemon.Controllers.AuthControllers;

[ApiController]
[Route("api/auth/oauth")]
public class OAuthController : ControllerBase
{
    private readonly IMemoryCache _cache;
    private const int MaxErrorLimit = 10;                
    private readonly TimeSpan ErrorCountWindow = TimeSpan.FromMinutes(5);
    private readonly TimeSpan BanDuration = TimeSpan.FromMinutes(60);

    public OAuthController(IMemoryCache cache)
    {
        _cache = cache;
    }
    public class OAuthCodeRequest
    {
        public string Code { get; set; }
    }

    [HttpGet("url")]
    [AllowAnonymous]
    public IActionResult GetOAuthURL([FromQuery] string state, string callback)
    {
        try
        {
            var clientId = IConfigBase.Config.ReadConfig()["oAuthMSLClientID"]?.ToString();
            if (string.IsNullOrEmpty(clientId)) clientId = MSLUser.DefaultClientId;
            var oauthUrl = $"https://user.camzy.tech/oauth/authorize?response_type=code&client_id={clientId}&redirect_uri={Uri.EscapeDataString(callback)}&state={state}";
            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = "获取成功",
                Data = new
                {
                    url = oauthUrl,
                }
            });
        }
        catch (Exception e)
        {
            return BadRequest(new ApiResponse<object>
            {
                Code = 400,
                Message = e.Message,
            });
        }
    }

    [HttpGet("status")]
    [AllowAnonymous]
    public IActionResult GetOAuthConfigStatus()
    {
        var clientId = IConfigBase.Config.ReadConfig()["oAuthMSLClientID"]?.ToString();
        if (string.IsNullOrEmpty(clientId)) clientId = MSLUser.DefaultClientId;
        return Ok(new ApiResponse<object>
        {
            Code = 200,
            Message = "",
            Data = new
            {
                allowOAuth = !string.IsNullOrEmpty(clientId),
                allowPasskey = AccountSecurityService.HasPasskeysForSite(Request)
            }
        });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] OAuthCodeRequest request)
    {
        var remoteIp = HttpContext.Connection.RemoteIpAddress;
        var clientIp = remoteIp?.ToString() ?? "127.0.0.1";
        bool isLocalIp = remoteIp != null && IPAddress.IsLoopback(remoteIp);

        string banKey = $"BAN_{clientIp}";
        string countKey = $"ERR_COUNT_{clientIp}";

        if (!isLocalIp && _cache.TryGetValue(banKey, out _))
        {
            return StatusCode(403, new ApiResponse<object>
            {
                Code = 403,
                Message = $"您的 IP 已被暂时封禁，请于 {BanDuration.TotalMinutes} 分钟后再试。"
            });
        }

        try
        {
            uint uid = await GetOpenIDAsync(request.Code);
            var user = IConfigBase.UserList.GetUserByOpenId(uid.ToString());
            if(user == null)
            {
                throw new Exception("此账号未绑定任何此 猫慧云 实例的任何账户");
            }

            if (!isLocalIp) _cache.Remove(countKey);

            // 成功登录后删除初始密码文件，防止凭据泄露
            var defaultCredPath = Path.Combine(IConfigBase.GetAppDataPath(), "默认账户信息.txt");
            if (System.IO.File.Exists(defaultCredPath))
            {
                try { System.IO.File.Delete(defaultCredPath); } catch { }
            }

            IConfigBase.UserList.UpdateLastLoginTime(user.Username);
            string token = JwtUtils.GenerateToken(user);

            var resultData = new
            {
                token,
                userInfo = new
                {
                    user.Id,
                    user.Username,
                    user.Avatar,
                    user.Role,
                    user.Resources,
                    user.LastLoginTime
                }
            };

            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = "登录成功",
                Data = resultData
            });
        }
        catch (Exception)
        {
            if (!isLocalIp)
            {
                _cache.TryGetValue(countKey, out int currentCount);
                currentCount++;

                if (currentCount >= MaxErrorLimit)
                {
                    _cache.Set(banKey, true, BanDuration);
                    _cache.Remove(countKey);
                    
                    return StatusCode(403, new ApiResponse<object>
                    {
                        Code = 403,
                        Message = $"错误次数过多，您的 IP 已被封禁 {BanDuration.TotalMinutes} 分钟。"
                    });
                }
                _cache.Set(countKey, currentCount, ErrorCountWindow);
            }

            return StatusCode(401, new ApiResponse<object>
            {
                Code = 401,
                Message = "OAuth 验证或登录失败",
            });
        }
    }

    [HttpPost("bind")]
    public async Task<IActionResult> Bind([FromBody] OAuthCodeRequest request)
    {
        try
        {
            var userId = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new ApiResponse<object> { Code = 401, Message = "未授权或Token无效" });
            }

            uint mslUid = await GetOpenIDAsync(request.Code);
            bool success = IConfigBase.UserList.BindUserOpenId(userId, mslUid.ToString());

            if (!success)
            {
                return BadRequest(new ApiResponse<object>
                {
                    Code = 400,
                    Message = "绑定失败：用户不存在，或该猫慧云账号已被其他用户绑定。",
                });
            }

            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = "绑定成功"
            });
        }
        catch (Exception e)
        {
            return BadRequest(new ApiResponse<object>
            {
                Code = 400,
                Message = e.Message,
            });
        }
    }

    [HttpPost("unbind")]
    public IActionResult Unbind()
    {
        try
        {
            var userId = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new ApiResponse<object> { Code = 401, Message = "未授权或Token无效" });
            }

            // 解绑
            bool success = IConfigBase.UserList.UnbindUserOpenId(userId);

            if (!success)
            {
                return BadRequest(new ApiResponse<object>
                {
                    Code = 400,
                    Message = "解绑失败：用户不存在或发生错误",
                });
            }

            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = "解绑成功"
            });
        }
        catch (Exception e)
        {
            return BadRequest(new ApiResponse<object>
            {
                Code = 400,
                Message = e.Message,
            });
        }
    }


    private async Task<uint> GetOpenIDAsync(string code)
    {
        // 独立 confidential 应用凭证：client_id 兜底内置默认；secret 仅后端配置读取，不下发前端。
        var config = IConfigBase.Config.ReadConfig();
        var clientId = string.IsNullOrEmpty(config["oAuthMSLClientID"]?.ToString())
            ? MSLUser.DefaultClientId
            : config["oAuthMSLClientID"]!.ToString();
        var clientSecret = config["oAuthMSLClientSecret"]?.ToString() ?? "";
        if (string.IsNullOrEmpty(clientSecret))
        {
            throw new Exception("后端尚未配置用户中心应用密钥，请在 Daemon 后端配置中填写 client_secret。");
        }

        HttpService.HttpResponse res = await MSLUser.PostAsync("/oauth/exchangeAccessToken", HttpService.PostContentType.Json, new
        {
            code,
            client_id = clientId,
            client_secret = clientSecret,
        });
        if (res.IsSuccessStatusCode)
        {
            JObject jobj_token = JObject.Parse(res.Content ?? "{}");
            string accessToken = jobj_token["access_token"]?.ToString() ?? "";

            if (!string.IsNullOrEmpty(accessToken))
            {
                HttpService.HttpResponse res_user = await MSLUser.GetAsync("/oauth/user", null, new Dictionary<string, string>
                {
                    ["Authorization"] = $"Bearer {accessToken}"
                });
                if (res_user.IsSuccessStatusCode)
                {
                    JObject jobj_user = JObject.Parse(res_user.Content ?? "{}");
                    uint uid = jobj_user["uid"]?.Value<uint>() ?? 0;
                    if (uid != 0)
                    {
                        return uid;
                    }
                }
                throw new Exception("用户中心获取用户信息失败！");
            }
        }
        throw new Exception("用户中心验证 Code 失败！");
    }
}

