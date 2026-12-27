using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MaioKc.Daemon.Utils;
using MaioKc.Daemon.Utils.ConfigUtils;
using MaioKc.SDK.Models;

namespace MaioKc.Daemon.Controllers;

/// <summary>
/// 本地日志导出与「猫慧云 Log 平台」分享。
/// 本地部署不做自动联网日志上报：分享必须在管理端手动触发。
/// </summary>
[ApiController]
public class LogsController : ControllerBase
{
    /// <summary>猫慧云 Log 平台默认地址，可用环境变量 MAIOKC_LOG_API 覆盖。</summary>
    private const string DefaultLogPlatformBase = "https://log.camzy.tech";

    /// <summary>平台限制：单条日志最多 200 个文件、总大小 20 MiB。</summary>
    private const int MaxShareFiles = 200;
    private const long MaxShareTotalBytes = 20 * 1024 * 1024;

    private static string GetLogPlatformBase() =>
        (Environment.GetEnvironmentVariable("MAIOKC_LOG_API") ?? DefaultLogPlatformBase).TrimEnd('/');

    private static string CurrentVersion()
    {
        var v = Assembly.GetEntryAssembly()?.GetName().Version;
        return v == null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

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

    /// <summary>
    /// 把日志文件上传到猫慧云 Log 平台，返回公开分享地址与删除令牌。
    /// 请求体：{ files: [{ name, content }], content, source, metadata: [{ key, value, label }] }
    /// 只给 content 时按 latest.log 处理，兼容旧客户端。
    /// </summary>
    [HttpPost("api/logs/share")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> ShareLogsAsync([FromBody] LogShareRequest? request)
    {
        try
        {
            var files = new List<object>();

            if (request?.Files is { Count: > 0 })
            {
                foreach (var f in request.Files)
                {
                    if (string.IsNullOrWhiteSpace(f?.Content)) continue;
                    var name = string.IsNullOrWhiteSpace(f.Name) ? $"log-{files.Count + 1}.log" : f.Name!.Trim();
                    if (name.Length > 512)
                        return BadRequest(Fail("文件名过长（最长 512 字符）。"));
                    files.Add(new { name, content = f.Content });
                }
            }
            else if (!string.IsNullOrWhiteSpace(request?.Content))
            {
                files.Add(new { name = "latest.log", content = request.Content });
            }

            // 未显式给文件时，回退到守护进程本地日志目录（最近的若干个）
            if (files.Count == 0)
            {
                foreach (var f in ReadLocalDaemonLogs()) files.Add(f);
            }

            if (files.Count == 0)
                return BadRequest(Fail("没有可分享的日志内容。"));

            if (files.Count > MaxShareFiles)
                return BadRequest(Fail($"一次最多分享 {MaxShareFiles} 个文件，当前 {files.Count} 个。"));

            var totalBytes = files.Sum(f => Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(f)));
            if (totalBytes > MaxShareTotalBytes)
                return BadRequest(Fail($"日志总量超过平台上限（20 MiB），当前约 {totalBytes / 1024 / 1024} MiB。"));

            var payload = new Dictionary<string, object?>
            {
                ["files"] = files,
                ["source"] = string.IsNullOrWhiteSpace(request?.Source) ? $"maiokc/{CurrentVersion()}" : request!.Source,
            };

            if (request?.Metadata is { Count: > 0 })
            {
                payload["metadata"] = request.Metadata
                    .Where(m => !string.IsNullOrWhiteSpace(m?.Key))
                    .Select(m => new { key = m!.Key, value = m.Value ?? "", label = m.Label ?? m.Key })
                    .ToList();
            }

            var baseUrl = GetLogPlatformBase();
            var resp = await GeneralApi.PostAsync($"{baseUrl}/v1/log", HttpService.PostContentType.Json, payload,
                timeout: TimeSpan.FromSeconds(60));

            // 网络抖动（DNS 失败 / 连接被重置）重试一次，避免偶发失败直接报错
            if (resp.StatusCode == 0)
            {
                resp = await GeneralApi.PostAsync($"{baseUrl}/v1/log", HttpService.PostContentType.Json, payload,
                    timeout: TimeSpan.FromSeconds(60));
            }

            if (resp.StatusCode == 0)
                return BadRequest(Fail($"无法连接猫慧云 Log 平台（{baseUrl}）：{Trim(resp.ResponseException?.ToString())}"));

            if (!resp.IsSuccessStatusCode || string.IsNullOrWhiteSpace(resp.Content))
                return BadRequest(Fail($"日志平台返回异常（HTTP {resp.StatusCode}）：{Trim(resp.Content)}"));

            using var doc = JsonDocument.Parse(resp.Content);
            var root = doc.RootElement;

            if (root.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.False)
                return BadRequest(Fail($"日志平台拒绝上传：{Trim(resp.Content)}"));

            string Get(string key) =>
                root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

            var id = Get("id");
            if (string.IsNullOrEmpty(id))
                return BadRequest(Fail($"日志平台返回缺少 id：{Trim(resp.Content)}"));

            var fileCount = root.TryGetProperty("fileCount", out var fc) && fc.TryGetInt32(out var fcv) ? fcv : files.Count;
            var deduplicated = root.TryGetProperty("deduplicated", out var dd) && dd.ValueKind == JsonValueKind.True;

            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = deduplicated ? "该日志平台已有相同内容，返回已有分享地址。" : "已上传到猫慧云 Log 平台。",
                Data = new
                {
                    id,
                    url = Get("url"),
                    raw = Get("raw"),
                    filesUrl = Get("filesUrl"),
                    token = Get("token"),
                    fileCount,
                    deduplicated,
                    platform = baseUrl,
                },
            });
        }
        catch (Exception ex)
        {
            return BadRequest(Fail("上传到日志平台失败：" + ex.Message));
        }
    }

    private static ApiResponse<object> Fail(string message) => new() { Code = 400, Message = message };

    private static string Trim(string? text) =>
        string.IsNullOrEmpty(text) ? "(空响应)" : (text.Length > 300 ? text[..300] + "…" : text);

    /// <summary>读取守护进程本地日志（最多 5 个最新文件，避免撑爆平台配额）。</summary>
    private static List<object> ReadLocalDaemonLogs()
    {
        var result = new List<object>();
        var logDir = Path.Combine(IConfigBase.GetAppDataPath(), "Logs");
        if (!Directory.Exists(logDir)) return result;

        var files = new DirectoryInfo(logDir).GetFiles("*.txt", SearchOption.TopDirectoryOnly)
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Take(5);

        foreach (var f in files)
        {
            try
            {
                var info = new FileInfo(f.FullName);
                // 单个文件截断到 4 MiB，保留尾部（最新的内容在尾部）
                const long cap = 4 * 1024 * 1024;
                string content;
                if (info.Length > cap)
                {
                    using var fs = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    fs.Seek(-cap, SeekOrigin.End);
                    using var reader = new StreamReader(fs, Encoding.UTF8);
                    content = "[日志过长，仅保留末尾 4 MiB]\n" + reader.ReadToEnd();
                }
                else
                {
                    using var fs = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var reader = new StreamReader(fs, Encoding.UTF8);
                    content = reader.ReadToEnd();
                }

                if (string.IsNullOrWhiteSpace(content)) continue;
                result.Add(new { name = f.Name, content });
            }
            catch
            {
                // 单个文件读失败不影响其余文件
            }
        }

        return result;
    }
}

public class LogShareRequest
{
    public List<LogShareFile>? Files { get; set; }
    public string? Content { get; set; }
    public string? Source { get; set; }
    public List<LogShareMetadata>? Metadata { get; set; }
}

public class LogShareFile
{
    public string? Name { get; set; }
    public string? Content { get; set; }
}

public class LogShareMetadata
{
    public string? Key { get; set; }
    public string? Value { get; set; }
    public string? Label { get; set; }
}
