using System.IO.Compression;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MaioKc.Daemon.Utils.ConfigUtils;
using MaioKc.SDK.Models;

namespace MaioKc.Daemon.Controllers;

/// <summary>
/// 本地日志导出。本地部署不做联网日志上报，仅提供本地日志打包下载。
/// </summary>
[ApiController]
public class LogsController : ControllerBase
{
    [HttpGet("api/logs/export")]
    [Authorize(Roles = "admin")]
    public IActionResult ExportLogs()
    {
        var logDir = Path.Combine(IConfigBase.GetAppDataPath(), "Logs");

        var files = Directory.Exists(logDir)
            ? Directory.GetFiles(logDir, "*.txt", SearchOption.TopDirectoryOnly)
            : Array.Empty<string>();

        if (files.Length == 0)
        {
            return BadRequest(new ApiResponse<object>
            {
                Code = 400,
                Message = "当前没有可导出的本地日志文件。",
            });
        }

        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var zipName = $"maiokc-logs-{stamp}.zip";

        var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in files)
            {
                archive.CreateEntryFromFile(file, Path.GetFileName(file));
            }
        }
        memory.Position = 0;

        return File(memory, "application/zip", zipName);
    }
}
