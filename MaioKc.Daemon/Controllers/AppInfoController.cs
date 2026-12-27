using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MaioKc.Daemon.Hubs;
using MaioKc.Daemon.Utils;
using MaioKc.Daemon.Utils.ConfigUtils;
using Newtonsoft.Json.Linq;
using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using MaioKc.SDK.Models;
using MaioKc.SDK.IServices;

namespace MaioKc.Daemon.Controllers;

[ApiController]
public class AppInfoController : ControllerBase
{
    private readonly IHubContext<DaemonUpdateHub> _updateHubContext;
    private readonly IHostApplicationLifetime _appLifetime;
    private readonly IInstanceLifecycleService _lifecycleService;

    // 构造函数注入
    public AppInfoController(
        IHubContext<DaemonUpdateHub> updateHubContext,
        IHostApplicationLifetime appLifetime,
        IInstanceLifecycleService lifecycleService)
    {
        _updateHubContext = updateHubContext;
        _appLifetime = appLifetime;
        _lifecycleService = lifecycleService;
    }

    [HttpGet("api/status")]
    public IActionResult GetStatus()
    {
        // 获取中间件截取的用户名
        var currentUserId = User.FindFirst("UserId")?.Value;

        string displayName = "未登录用户";
        string displayAvatar = "/logo.png";
        var roles = new List<string>();

        if (!string.IsNullOrEmpty(currentUserId))
        {
            var userInfo = IConfigBase.UserList.GetUserById(currentUserId);
            if (userInfo != null)
            {
                displayName = !string.IsNullOrEmpty(userInfo.Name) ? userInfo.Name : userInfo.Username;
                displayAvatar = userInfo.Avatar;

                // 处理权限
                if (string.Equals(userInfo.Role, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    roles.Add("all");
                }
                else
                {
                    roles.Add("user");
                }
            }

            string osType;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                osType = "Windows";
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                osType = "Linux";
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                osType = "macOS";
            }
            else
            {
                osType = RuntimeInformation.OSDescription;
            }

            string clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

            var systemInfo = new JObject
            {
                ["netVersion"] = RuntimeInformation.FrameworkDescription,
                ["osType"] = osType,
                ["osVersion"] = RuntimeInformation.OSDescription,
                ["osArchitecture"] = RuntimeInformation.OSArchitecture.ToString(),
                ["hostname"] = Environment.MachineName,
            };

            var statusData = new JObject
            {
                ["clientName"] = "MaioKc Daemon",
                ["version"] = PlatFormServices.GetFormattedVersion(),
                ["id"] = currentUserId,
                ["user"] = displayName,
                ["username"] = userInfo?.Username ?? "user",
                ["avatar"] = displayAvatar,
                ["roles"] = JToken.FromObject(roles),
                ["userIp"] = clientIp,
                ["serverTime"] = DateTime.Now,
                ["targetFrontendVersion"] = new JObject
                {
                    ["desktop"] = PlatFormServices.GetAssemblyMetadata("TargetDesktopVersion"),
                    ["panel"] = PlatFormServices.GetAssemblyMetadata("TargetPanelVersion")
                },
                ["systemInfo"] = systemInfo
            };

            var response = new ApiResponse<JObject>
            {
                Code = 200,
                Message = "猫慧云 Daemon 状态正常",
                Data = statusData
            };
            return Ok(response);
        }
        else
        {
            return BadRequest(new ApiResponse<object>()
            {
                Code = 400,
                Message = "用户信息错误",
            });
        }
    }

    [HttpGet("api/update/info")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> GetUpdateInfoAsync()
    {
        try
        {
            var localVerObj = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version("0.0.0.0");
            if (IsEmbeddedDaemon())
            {
                return Ok(new ApiResponse<object>()
                {
                    Code = 200,
                    Message = "内置守护进程由应用更新机制统一管理。",
                    Data = new
                    {
                        needUpdate = false,
                        currentVersion = localVerObj.ToString(),
                        latestVersion = localVerObj.ToString(),
                        status = "managed",
                        environment = "desktop-bundle",
                        log = (string?)null,
                    }
                });
            }

            string environment;
            if (PlatFormServices.IsHomebrewInstallation())
            {
                environment = "homebrew";
            }
            else
            {
                environment = "native";
            }

            // 拉取云端自更新清单，比对本地与远端版本
            var daemonManifest = await GetDaemonManifestAsync();
            string latestVersion = localVerObj.ToString();
            bool needUpdate = false;
            string? releaseLog = null;
            string? publishedAt = null;

            if (daemonManifest != null)
            {
                var remoteVersion = daemonManifest["version"]?.ToString();
                if (!string.IsNullOrWhiteSpace(remoteVersion))
                {
                    latestVersion = remoteVersion;
                    needUpdate = IsNewerVersion(remoteVersion, localVerObj);
                    releaseLog = daemonManifest["releaseNotes"]?.ToString();
                    publishedAt = daemonManifest["publishedAt"]?.ToString();
                }
            }

            var responseData = new
            {
                needUpdate,
                currentVersion = localVerObj.ToString(),
                latestVersion,
                status = daemonManifest != null ? "online" : "offline",
                environment,
                log = releaseLog,
                publishedAt,
            };

            return Ok(new ApiResponse<object>()
            {
                Code = 200,
                Message = "获取更新信息成功",
                Data = responseData
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new ApiResponse<object>()
            {
                Code = 400,
                Message = "获取更新信息失败: " + ex.Message,
            });
        }
    }

    // 辅助方法：版本归一化
    private static Version NormalizeVersion(Version v)
    {
        return new Version(
            v.Major < 0 ? 0 : v.Major,
            v.Minor < 0 ? 0 : v.Minor,
            v.Build < 0 ? 0 : v.Build,
            v.Revision < 0 ? 0 : v.Revision
        );
    }

    // 云端自更新源基址：环境变量优先，缺省回退 CNB 仓库（清单 releases/manifest.json，工件走 CNB Release 直链）
    private const string DefaultUpdateBase = "https://cnb.cool/maio.ke/panel/-/git/raw/dev";

    private static string GetUpdateBase() =>
        Environment.GetEnvironmentVariable("MAIOKC_UPDATE_BASE")?.TrimEnd('/') ?? DefaultUpdateBase;

    // 当前运行平台键，与 manifest.json 中 artifacts 段的键对齐
    private static string CurrentPlatformKey()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "windows-arm64" : "windows-x64";
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            return RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "osx-arm64" : "osx-x64";
        return RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux-x64";
    }

    // 本地发行目录（与 app.liminalily.com 站点根一致），云端清单被 CDN 拦截时回退
    private static string? GetLocalReleaseDir()
    {
        var dir = Environment.GetEnvironmentVariable("MAIOKC_UPDATE_DIR");
        return string.IsNullOrWhiteSpace(dir) ? null : dir;
    }

    // 拉取云端 manifest.json 的 daemon 段；云端不可达时回退本地发行目录；均失败返回 null
    private async Task<JObject?> GetDaemonManifestAsync()
    {
        try
        {
            var manifestUrl = $"{GetUpdateBase()}/releases/manifest.json";
            var resp = await GeneralApi.GetAsync(manifestUrl, timeout: TimeSpan.FromSeconds(10));
            if (resp.IsSuccessStatusCode && !string.IsNullOrWhiteSpace(resp.Content))
            {
                var root = JObject.Parse(resp.Content);
                if (root["daemon"] is JObject online)
                    return online;
            }
        }
        catch
        {
            // 继续尝试本地清单
        }

        try
        {
            var localDir = GetLocalReleaseDir();
            if (localDir == null) return null;
            var localManifest = Path.Combine(localDir, "releases", "manifest.json");
            if (!System.IO.File.Exists(localManifest)) return null;
            var localRoot = JObject.Parse(await System.IO.File.ReadAllTextAsync(localManifest));
            return localRoot["daemon"] as JObject;
        }
        catch
        {
            return null;
        }
    }

    // 远端版本是否高于本地版本
    private static bool IsNewerVersion(string? remote, Version local)
    {
        if (string.IsNullOrWhiteSpace(remote))
            return false;
        if (!Version.TryParse(remote.Trim(), out var remoteVer))
            return false;
        return NormalizeVersion(remoteVer).CompareTo(NormalizeVersion(local)) > 0;
    }

    [HttpGet("api/update/download")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> GetUpdateDownloadLinkAsync()
    {
        try
        {
            if (IsEmbeddedDaemon())
            {
                return BadRequest(new ApiResponse<object>()
                {
                    Code = 400,
                    Message = "内置守护进程由应用更新机制统一管理，不能单独下载更新。",
                });
            }

            // 从云端清单取当前平台工件下载直链与校验值
            var daemonManifest = await GetDaemonManifestAsync();
            var platform = CurrentPlatformKey();
            string fileUrl = "";
            string sha256 = "";

            if (daemonManifest?["artifacts"]?[platform] is JObject artifact)
            {
                fileUrl = artifact["url"]?.ToString() ?? "";
                sha256 = artifact["sha256"]?.ToString() ?? "";
            }

            return Ok(new ApiResponse<object>()
            {
                Code = 200,
                Message = "获取更新下载链接成功",
                Data = new
                {
                    web = "",
                    file = fileUrl,
                    sha256,
                    platform
                }
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new ApiResponse<object>()
            {
                Code = 400,
                Message = "获取更新下载链接失败: " + ex.Message,
            });
        }
    }

    #region 更新自身程序

    /// <summary>
    /// 检测当前守护进程是否由 macOS .app 内置启动。
    /// </summary>
    private static bool IsEmbeddedDaemon()
    {
        return string.Equals(
            Environment.GetEnvironmentVariable("MaioKc_EMBEDDED_DAEMON"),
            "true",
            StringComparison.OrdinalIgnoreCase);
    }

    [HttpPost("api/update")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> PostUpdate([FromQuery] bool autoRestart = true)
    {
        if (IsEmbeddedDaemon())
        {
            return BadRequest(new ApiResponse<object>
            {
                Code = 400,
                Message = "内置守护进程由应用更新机制统一管理，不能单独更新。",
            });
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return BadRequest(new ApiResponse<object>
            {
                Code = 400,
                Message = "Windows 部署暂不支持在线自更新，请下载发行包覆盖。",
            });
        }

        // 读取云端清单，取当前平台的工件地址与校验值
        var daemonManifest = await GetDaemonManifestAsync();
        var platform = CurrentPlatformKey();
        var artifact = daemonManifest?["artifacts"]?[platform] as JObject;
        string artifactUrl = artifact?["url"]?.ToString() ?? "";
        string sha256 = artifact?["sha256"]?.ToString() ?? "";
        string remoteVersion = daemonManifest?["version"]?.ToString() ?? "";

        if (string.IsNullOrWhiteSpace(artifactUrl))
        {
            return BadRequest(new ApiResponse<object>
            {
                Code = 400,
                Message = "更新源未提供当前平台的更新包，请检查自更新清单。",
            });
        }

        var localVersion = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version("0.0.0.0");
        if (!IsNewerVersion(remoteVersion, localVersion))
        {
            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = "当前已是最新版本，无需更新。",
                Data = new { currentVersion = localVersion.ToString(), latestVersion = remoteVersion, updated = false },
            });
        }

        // 立即返回，更新在后台执行：下载 → 校验 → 替换 → 重启
        _ = Task.Run(() => ApplyNativeUpdateAsync(artifactUrl, sha256, remoteVersion, autoRestart));

        return Ok(new ApiResponse<object>
        {
            Code = 200,
            Message = "已开始更新，守护进程将在完成后自动重启。",
            Data = new { currentVersion = localVersion.ToString(), latestVersion = remoteVersion, updated = true, platform },
        });
    }

    /// <summary>
    /// 原生部署自更新：下载新二进制、校验 SHA256、写替换脚本并退出，由脚本替换文件后重启服务。
    /// </summary>
    private async Task ApplyNativeUpdateAsync(string artifactUrl, string sha256, string remoteVersion, bool autoRestart)
    {
        string? dir = Path.GetDirectoryName(Environment.ProcessPath);
        if (string.IsNullOrEmpty(dir))
            throw new InvalidOperationException("无法定位守护进程所在目录");

        string exeName = Path.GetFileName(Environment.ProcessPath)!;
        string newPath = Path.Combine(dir, exeName + ".new");
        string scriptPath = Path.Combine(dir, "apply-update.sh");

        try
        {
            await SendUpdateProgressAsync(0, "0 KB/s", "downloading", $"正在下载 {remoteVersion} 更新包...");

            bool downloaded = false;
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("MaioKcDaemon/1.0");

                using var resp = await http.GetAsync(artifactUrl, HttpCompletionOption.ResponseHeadersRead);
                resp.EnsureSuccessStatusCode();
                long total = resp.Content.Headers.ContentLength ?? 0;
                await using var src = await resp.Content.ReadAsStreamAsync();
                await using var dst = new FileStream(newPath, FileMode.Create, FileAccess.Write, FileShare.None);
                var buffer = new byte[81920];
                long read = 0;
                int n;
                while ((n = await src.ReadAsync(buffer)) > 0)
                {
                    await dst.WriteAsync(buffer.AsMemory(0, n));
                    read += n;
                    if (total > 0)
                        await SendUpdateProgressAsync(Math.Round(read * 100.0 / total, 1), "—", "downloading", "正在下载更新包...");
                }
                downloaded = true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"远程下载失败，尝试本地发行目录: {ex.Message}");
            }

            // 云端下载失败时，从本机发行目录直接取同名工件（与站点根一致）
            if (!downloaded)
            {
                var localDir = GetLocalReleaseDir();
                var fileName = Path.GetFileName(new Uri(artifactUrl).AbsolutePath);
                var localFile = localDir == null ? null : Path.Combine(localDir, "releases", fileName);
                if (localFile == null || !System.IO.File.Exists(localFile))
                    throw new InvalidOperationException("更新包下载失败，且本地发行目录中没有对应工件");

                await SendUpdateProgressAsync(50, "—", "downloading", "正在从本机发行目录复制更新包...");
                System.IO.File.Copy(localFile, newPath, true);
            }

            // 校验
            if (!string.IsNullOrWhiteSpace(sha256))
            {
                await SendUpdateProgressAsync(100, "—", "verifying", "正在校验更新包...");
                string actual;
                await using (var fs = System.IO.File.OpenRead(newPath))
                {
                    actual = Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(fs)).ToLowerInvariant();
                }
                if (!string.Equals(actual, sha256.Trim().ToLowerInvariant(), StringComparison.Ordinal))
                {
                    System.IO.File.Delete(newPath);
                    throw new InvalidOperationException("更新包校验失败，已丢弃本次下载");
                }
            }

            System.IO.File.SetUnixFileMode(newPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                                          | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                                          | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

            // 服务名：环境变量优先，缺省 maokc
            string serviceName = Environment.GetEnvironmentVariable("MAIOKC_SERVICE_NAME") ?? "maokc";
            int pid = Environment.ProcessId;

            string script = $"""
                #!/bin/sh
                # 由猫慧云守护进程自动生成：等待旧进程退出后替换二进制并重启服务
                DIR="{dir}"
                PID={pid}
                i=0
                while [ $i -lt 60 ]; do
                    kill -0 $PID 2>/dev/null || break
                    sleep 1
                    i=$((i+1))
                done
                mv -f "$DIR/{exeName}.new" "$DIR/{exeName}" || exit 1
                chmod 755 "$DIR/{exeName}"
                rm -f "$DIR/apply-update.sh"
                if command -v systemctl >/dev/null 2>&1; then
                    sudo -n systemctl restart {serviceName} 2>/dev/null || systemctl restart {serviceName} 2>/dev/null || true
                fi
                """;

            await System.IO.File.WriteAllTextAsync(scriptPath, script.Replace("\r\n", "\n"));
            System.IO.File.SetUnixFileMode(scriptPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                                            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                                            | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

            if (autoRestart)
            {
                await StopInstancesForUpdateAsync(100);
            }

            await SendUpdateProgressAsync(100, "—", "restarting", "更新已就绪，正在重启守护进程...");

            // 必须让更新脚本脱离当前服务的 cgroup：systemd 停服务时会把同 cgroup 的子进程一起杀掉，
            // 因此优先用 systemd-run 起一个独立的瞬态单元，失败再退回 setsid 后台运行。
            string logPath = Path.Combine(dir, "apply-update.log");
            string detachedCmd =
                $"sudo -n systemd-run --collect --no-block --unit=maokc-selfupdate --property=Type=oneshot " +
                $"--property=StandardOutput=append:{logPath} --property=StandardError=append:{logPath} " +
                $"/bin/sh '{scriptPath}'";

            bool submitted = false;
            try
            {
                var psi = new ProcessStartInfo("/bin/sh", $"-c \"{detachedCmd}\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = dir,
                };
                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    proc.WaitForExit(8000);
                    submitted = proc.HasExited && proc.ExitCode == 0;
                    if (!submitted)
                        Console.WriteLine($"systemd-run 提交更新脚本失败，退出码 {proc.ExitCode}，改用 setsid");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"systemd-run 提交异常: {ex.Message}");
            }

            if (!submitted)
            {
                var fallback = new ProcessStartInfo("/bin/sh", $"-c \"setsid /bin/sh '{scriptPath}' </dev/null >>'{logPath}' 2>&1 &\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = dir,
                };
                Process.Start(fallback);
            }

            await Task.Delay(800);
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            try
            {
                if (System.IO.File.Exists(newPath)) System.IO.File.Delete(newPath);
                await _updateHubContext.Clients.All.SendAsync("UpdateFailed", ex.Message);
            }
            catch
            {
                // 忽略通知失败
            }
            Console.WriteLine($"自更新失败: {ex}");
        }
    }

    /// <summary>
    /// 后台执行完整的更新流程
    /// </summary>
    private async Task PerformUpdateProcessAsync(bool autoRestart, bool isHomebrewInstallation)
    {
        try
        {
            if (isHomebrewInstallation)
            {
                await PerformHomebrewUpdateProcessAsync();
                return;
            }

            await SendUpdateProgressAsync(0, "0 KB/s", "downloading", "正在获取版本信息...");

            // 获取系统信息
            string osParam = PlatFormServices.GetOs().Replace("MacOS", "macOS");
            string archParam = PlatFormServices.GetOsArch().Replace("amd64", "x64");

            // 获取下载直链
            HttpService.HttpResponse res =
                await MSLApi.GetAsync($"/download/update?software=MaioKc&system={osParam}&arch={archParam}", null);

            if (!res.IsSuccessStatusCode)
                throw new Exception($"获取下载地址失败: {res.StatusCode}");

            JObject remoteJObj = JObject.Parse(res.Content ?? "{}");
            string downloadUrl = remoteJObj["data"]?["file"]?.ToString() ?? string.Empty;

            if (string.IsNullOrEmpty(downloadUrl))
                throw new Exception("更新服务器返回的下载地址为空");

            // 准备路径
            bool isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            string archiveExt = isWindows ? ".zip" : ".tar.gz";
            string archivePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"update_package{archiveExt}");

            // 定义解压后的新文件临时名称
            string currentExeName = Path.GetFileName(Process.GetCurrentProcess().MainModule?.FileName);
            string newFileTempName = currentExeName + ".new";
            string newFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, newFileTempName);

            // 清理残留
            if (System.IO.File.Exists(archivePath)) System.IO.File.Delete(archivePath);
            if (System.IO.File.Exists(newFilePath)) System.IO.File.Delete(newFilePath);

            // 下载
            var downloader = new ParallelDownloader(parallelCount: 1);
            var (success, errorMsg) = await downloader.DownloadFileAsync(downloadUrl, archivePath,
                async (progress, speed) =>
                {
                    await SendUpdateProgressAsync(Math.Round(progress, 2), speed, "downloading", "正在下载更新包...");
                }
            );

            if (!success) throw new Exception($"下载失败: {errorMsg}");

            //解压
            await SendUpdateProgressAsync(100, "0 KB/s", "extracting", "下载完成，正在解压核心文件...");
            // 启动更新脚本并自动重启
            await ExtractCoreFile(archivePath, newFilePath, isWindows);

            if (autoRestart)
            {
                await StopInstancesForUpdateAsync(100);

                await SendUpdateProgressAsync(100, "0 KB/s", "preparing", "准备重启守护进程...");
                await StartUpdateScriptAndExitAsync(newFileTempName, isWindows);
            }
            else
            {
                // 不自动重启，只通知前端更新完成
                await SendUpdateProgressAsync(100, "0 KB/s", "completed", "更新文件准备完成，等待重启...");

                // 发送更新完成通知
                await _updateHubContext.Clients.All.SendAsync("UpdateCompleted", new
                {
                    newFilePath = newFileTempName,
                    message = "更新文件已准备完成，请手动重启守护进程以应用更新。",
                    autoRestart = false
                });
            }
        }
        catch (Exception ex)
        {
            await _updateHubContext.Clients.All.SendAsync("UpdateFailed", ex.Message);
            Console.WriteLine($"更新失败: {ex}");
        }
    }

    /// <summary>
    /// 通过 Homebrew 更新守护进程并重启服务
    /// </summary>
    private async Task PerformHomebrewUpdateProcessAsync()
    {
        string? brewPath = PlatFormServices.GetHomebrewBrewPath(RuntimeInformation.ProcessArchitecture);
        if (string.IsNullOrEmpty(brewPath) || !System.IO.File.Exists(brewPath))
        {
            throw new FileNotFoundException("未找到当前架构对应的 Homebrew 可执行文件。", brewPath);
        }

        await SendUpdateProgressAsync(0, "0 KB/s", "updating_tap", "正在更新 Homebrew 软件源信息...");

        // 先更新软件源信息，确保后续升级使用最新的 Formula 元数据。
        var updateResult = await RunProcessAsync(brewPath, "update");
        EnsureHomebrewCommandSucceeded("brew update", updateResult);

        // 信任当前 Formula，避免因为 Tap 未受信任而导致升级失败。
        var trustResult = await RunProcessAsync(
            brewPath,
            "trust",
            "--formula",
            "mslteam/tap/maiokc-daemon");
        EnsureHomebrewCommandSucceeded(
            "brew trust --formula mslteam/tap/maiokc-daemon",
            trustResult);

        await SendUpdateProgressAsync(25, "0 KB/s", "upgrading", "正在通过 Homebrew 更新 MaioKc-Daemon...");

        var upgradeResult = await RunProcessAsync(
            brewPath,
            "upgrade",
            "mslteam/tap/maiokc-daemon");
        EnsureHomebrewCommandSucceeded(
            "brew upgrade mslteam/tap/maiokc-daemon",
            upgradeResult);

        await StopInstancesForUpdateAsync(90);

        await SendUpdateProgressAsync(100, "0 KB/s", "restarting", "Homebrew 更新完成，正在重启服务...");
        await Task.Delay(1000);

        // Homebrew service 配置启用了 keep_alive。终止当前进程后，由 launchd 自动拉起新版本。
        using Process? killProcess = Process.Start(
            CreateProcessStartInfo("/bin/kill", "-TERM", Environment.ProcessId.ToString()));
        if (killProcess == null)
        {
            throw new Exception("无法重启服务。请手动执行 brew services restart maiokc-daemon");
        }
    }

    private static void EnsureHomebrewCommandSucceeded(
        string command,
        (int ExitCode, string StandardOutput, string StandardError) result)
    {
        if (result.ExitCode == 0) return;

        string errorMessage = string.IsNullOrWhiteSpace(result.StandardError)
            ? result.StandardOutput
            : result.StandardError;
        throw new Exception($"{command} 执行失败（退出代码 {result.ExitCode}）：{errorMessage.Trim()}");
    }

    private static async Task<(int ExitCode, string StandardOutput, string StandardError)> RunProcessAsync(
        string fileName,
        params string[] arguments)
    {
        var startInfo = CreateProcessStartInfo(fileName, arguments);
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new Exception($"无法启动命令：{fileName}");
        }

        Task<string> standardOutputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> standardErrorTask = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();
        return (process.ExitCode, await standardOutputTask, await standardErrorTask);
    }

    private static ProcessStartInfo CreateProcessStartInfo(string fileName, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(fileName) ?? Path.GetTempPath()
        };

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    /// <summary>
    /// 解压核心文件
    /// </summary>
    private async Task ExtractCoreFile(string archivePath, string destinationPath, bool isWindows)
    {
        if (isWindows)
        {
            using (ZipArchive archive = ZipFile.OpenRead(archivePath))
            {
                var entry = archive.Entries.FirstOrDefault(e =>
                                e.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            ?? archive.Entries.FirstOrDefault();

                if (entry == null) throw new Exception("更新包为空或格式错误");

                await entry.ExtractToFileAsync(destinationPath, overwrite: true);
            }
        }
        else
        {
            // 处理 Tar.gz
            using (FileStream fs = System.IO.File.OpenRead(archivePath))
            using (GZipStream gzipStream = new GZipStream(fs, CompressionMode.Decompress))
            {
                System.Formats.Tar.TarReader reader = new System.Formats.Tar.TarReader(gzipStream);
                System.Formats.Tar.TarEntry entry;
                while ((entry = reader.GetNextEntry()) != null)
                {
                    if (entry.EntryType == System.Formats.Tar.TarEntryType.Directory) continue;
                    await entry.ExtractToFileAsync(destinationPath, overwrite: true);
                    break;
                }
            }
        }

        System.IO.File.Delete(archivePath);
    }

    /// <summary>
    /// 生成更新脚本，运行脚本，并关闭当前应用
    /// </summary>
    private async Task StartUpdateScriptAndExitAsync(string newFileTempName, bool isWindows)
    {
        string appPath = AppDomain.CurrentDomain.BaseDirectory;
        string scriptPath;

        var currentProcess = Process.GetCurrentProcess();
        string currentModuleFileName = currentProcess.MainModule?.FileName;
        string currentExeName = Path.GetFileName(currentModuleFileName);

        bool isDotnetDll = currentModuleFileName != null && currentModuleFileName.EndsWith(".dll");
        bool isMacOS = RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

        if (isWindows)
        {
            // === Windows 逻辑 ===
            await SendUpdateProgressAsync(100, "0 KB/s", "restarting", "解压完成，即将重启应用...");
            await Task.Delay(2000);

            scriptPath = Path.Combine(appPath, "update_script.bat");
            string startCommand = isDotnetDll
                ? $"start \"\" \"dotnet\" \"{currentExeName}\""
                : $"start \"\" \"{currentExeName}\"";

            string batchContent = $@"
@echo off
cd /d ""{appPath}""
timeout /t 3 /nobreak > NUL
echo Installing update...
move /Y ""{newFileTempName}"" ""{currentExeName}""
if %errorlevel% neq 0 exit /b %errorlevel%
REM Clear Env
set ASPNETCORE_HOSTINGSTARTUPASSEMBLIES=
set DOTNET_MODIFIABLE_ASSEMBLIES=
set ASPNETCORE_ENVIRONMENT=Production
{startCommand}
del ""%~f0"" & exit
";
            System.IO.File.WriteAllText(scriptPath, batchContent, System.Text.Encoding.Default);

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = appPath
            });
        }
        else if (isMacOS)
        {
            // === macOS 逻辑 ===
            await SendUpdateProgressAsync(100, "0 KB/s", "permission_check", "正在请求终端控制权限，请在服务端确认...");

            scriptPath = Path.Combine(appPath, "update_script.sh");
            string executionCmd = isDotnetDll
                ? $"dotnet ./{Path.GetFileName(currentModuleFileName)}"
                : $"./{currentExeName}";

            // Shell 脚本
            string shellContent = $@"
#!/bin/bash
# 切换到脚本所在目录
cd ""$(dirname ""$0"")""

echo ""----------------------------------------""
echo ""[MaioKc] 自动更新程序已启动""
echo ""----------------------------------------""
echo ""正在等待旧进程退出...""
sleep 3

echo ""正在覆盖文件...""
mv -f ./{newFileTempName} ./{currentExeName}
chmod +x ./{currentExeName}

# 清除环境
export ASPNETCORE_HOSTINGSTARTUPASSEMBLIES=
export DOTNET_MODIFIABLE_ASSEMBLIES=
export ASPNETCORE_ENVIRONMENT=Production

echo ""正在启动新版本...""
# 直接运行
{executionCmd}

# 运行结束后删除脚本
rm -- ""$0""
";
            shellContent = shellContent.Replace("\r\n", "\n");
            System.IO.File.WriteAllText(scriptPath, shellContent);

            Process.Start("/bin/chmod", $"+x \"{scriptPath}\"").WaitForExit();

            // 生成 AppleScript 临时文件
            string appleScriptPath = Path.Combine(appPath, "update_launcher.scpt");
            string appleScriptContent = $@"
tell application ""Terminal""
    do script ""'{scriptPath}'""
    activate
end tell
";
            System.IO.File.WriteAllText(appleScriptPath, appleScriptContent);

            try
            {
                // 执行 osascript (阻塞等待用户授权)
                var osaProc = Process.Start(new ProcessStartInfo
                {
                    FileName = "/usr/bin/osascript",
                    Arguments = $"\"{appleScriptPath}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });

                // 等待权限确认完成
                osaProc?.WaitForExit();

                // 权限确认完毕，发送重启信号
                await SendUpdateProgressAsync(100, "0 KB/s", "restarting", "权限已确认，正在重启...");
                await Task.Delay(2000);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Update] 唤起终端失败: {ex.Message}");
            }
            finally
            {
                try
                {
                    System.IO.File.Delete(appleScriptPath);
                }
                catch
                {
                }
            }
        }
        else
        {
            // === Linux 逻辑 ===
            await SendUpdateProgressAsync(100, "0 KB/s", "restarting", "解压完成，即将重启应用...");
            await Task.Delay(2000);

            scriptPath = Path.Combine(appPath, "update_script.sh");
            string executionCmd = isDotnetDll
                ? $"dotnet ./{Path.GetFileName(currentModuleFileName)}"
                : $"./{currentExeName}";

            string serviceName = "maiokc";

            string shellContent = $@"#!/bin/bash
cd ""$(dirname ""$0"")""
sleep 3

# 覆盖文件（User=root，无权限问题）
mv -f ./{newFileTempName} ./{currentExeName}
chmod +x ./{currentExeName}

SERVICE_NAME=""{serviceName}""

# 检测 system 级 systemd 服务
if command -v systemctl >/dev/null 2>&1 && systemctl is-enabled ""$SERVICE_NAME"" >/dev/null 2>&1; then
    echo ""[Update] Systemd service detected. File replaced, exiting.""
    echo ""[Update] Systemd (Restart=always) will auto-restart with new binary after RestartSec=10.""
    rm -- ""$0""
    exit 0
fi

# 无 systemd 服务，直接 nohup 拉起
echo ""[Update] No Systemd service detected, starting via nohup...""
nohup env ASPNETCORE_HOSTINGSTARTUPASSEMBLIES= DOTNET_MODIFIABLE_ASSEMBLIES= ASPNETCORE_ENVIRONMENT=Production {executionCmd} < /dev/null > ./maiokc_update.log 2>&1 &

rm -- ""$0""
";
            shellContent = shellContent.Replace("\r\n", "\n");
            System.IO.File.WriteAllText(scriptPath, shellContent);

            Process.Start("/bin/chmod", $"+x \"{scriptPath}\"").WaitForExit();

            Process.Start(new ProcessStartInfo
            {
                FileName = "/bin/bash",
                Arguments = $"-c \"setsid /bin/bash '{scriptPath}' &\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = appPath
            });
        }

        Thread.Sleep(500);
        _appLifetime.StopApplication();
    }

    internal Task StopInstancesForUpdateAsync(double progress) =>
        _lifecycleService.StopAllServersAsync(ids =>
        {
            var instances = ids.Select(id =>
            {
                var name = IConfigBase.ServerList.GetServer(id)?.Name;
                return string.IsNullOrWhiteSpace(name) ? $"#{id}" : $"{name} (#{id})";
            });
            return SendUpdateProgressAsync(progress, "0 KB/s", "preparing",
                $"正在关闭 {ids.Count} 个实例（{string.Join("、", instances)}）");
        });

    private async Task SendUpdateProgressAsync(double progress, object speed, string stage, string message)
    {
        await _updateHubContext.Clients.All.SendAsync("UpdateProgress", new
        {
            progress = progress,
            speed = speed,
            stage = stage,
            status = message
        });
    }

    #endregion

    [HttpGet("api/ping")]
    [AllowAnonymous]
    public IActionResult Ping()
    {
        return Ok(new ApiResponse<object>
        {
            Code = 200,
            Message = "pong"
        });
    }
}
