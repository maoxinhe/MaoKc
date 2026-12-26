using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using MaioKc.Daemon.Utils;
using MaioKc.Daemon.Utils.ConfigUtils;
using MaioKc.Daemon.Services;
using MaioKc.SDK.Models;
using MaioKc.SDK.Models.Plugins;
using MaioKc.Daemon.Services.PluginsService;

namespace MaioKc.Daemon.Controllers.PluginsController;

[ApiController]
[Route("api/plugins")]
public class PluginManagerController : ControllerBase
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<PluginManagerController> _logger;
    private readonly PluginPackageService _packages;
    private readonly UploadSessionService _uploadSessions;

    public PluginManagerController(IMemoryCache cache, ILogger<PluginManagerController> logger, PluginPackageService packages, UploadSessionService uploadSessions)
    {
        _cache = cache;
        _logger = logger;
        _packages = packages;
        _uploadSessions = uploadSessions;
    }

    #region 插件本地上传与热重载

    [HttpPost("upload")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> UploadLocalPlugin([FromBody] UploadPluginRequest request)
    {
        if (!Guid.TryParseExact(request.FileId, "N", out _))
            return BadRequest(new ApiResponse<object> { Code = 400, Message = "文件 ID 无效" });
        if (!_uploadSessions.IsOwned(request.FileId, User))
            return BadRequest(new ApiResponse<object> { Code = 403, Message = "上传会话不存在、已过期或无权访问" });
        var tempPath = Path.Combine(IConfigBase.GetAppDataPath(), "Temp", "Uploads", request.FileId + ".tmp");
        if (!System.IO.File.Exists(tempPath)) return NotFound(new ApiResponse<object> { Code = 404, Message = "未找到已上传的临时文件" });
        try
        {
            var result = await _packages.InstallAsync(tempPath, request, HttpContext.RequestAborted);
            return Ok(new ApiResponse<object> { Code = 200, Message = result.Enabled ? "插件已安装并加载" : "插件已安装，保持禁用状态", Data = result });
        }
        catch (SyncConflictException ex) { return Conflict(new ApiResponse<object> { Code = 409, Message = ex.Message }); }
        catch (Exception ex)
        {
            _logger.LogError(ex, "插件安装失败");
            return BadRequest(new ApiResponse<object> { Code = 400, Message = ex.Message });
        }
        finally
        {
            if (System.IO.File.Exists(tempPath)) System.IO.File.Delete(tempPath);
            _uploadSessions.Remove(request.FileId);
        }
    }

    #endregion

}
