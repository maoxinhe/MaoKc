using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using MaioKc.Daemon.Utils.ConfigUtils;
using MaioKc.SDK.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MaioKc.Daemon.Services.Migration;

/// <summary>
/// 从上游 mslx 面板无损迁移实例到 MaioKc 面板。
///
/// 同源结构：旧 ServerList.json 每条记录对应一个 <see cref="McServerInfo.ServerInfo"/>。
/// 本服务负责：读取旧配置 -> 剥离已下线模块字段 -> 归一化托管前缀与目录路径 ->
/// 预检实例目录/核心/Java/世界目录 -> 登记进新 ServerList。实例文件默认原位接管，
/// 不复制、不删除；预检不通过的项在报告中标出，不阻塞其余实例登记。
/// </summary>
public class MigrationService
{
    private readonly ILogger<MigrationService> _logger;

    // 旧面板可能使用的实例清单文件名（同源主名 + 兼容大小写/旧名）。
    private static readonly string[] ServerListFileNames =
        ["ServerList.json", "serverlist.json", "Servers.json", "server.json"];

    // 已下线模块在旧配置中可能出现的键，迁移时不映射进新实例。
    private static readonly string[] RemovedModuleKeys =
    [
        "frp", "frpConfig", "tunnel", "docker", "container", "aiAnalysis",
        "aiLog", "skinApi", "yggdrasil", "sponsor", "afdian",
    ];

    private static readonly Regex ManagedJavaPrefix = new("^[A-Za-z0-9]+://Java/", RegexOptions.IgnoreCase);
    private static readonly Regex ManagedBackupPrefix = new("^[A-Za-z0-9]+://Backup/", RegexOptions.IgnoreCase);

    public MigrationService(ILogger<MigrationService> logger)
    {
        _logger = logger;
    }

    /// <summary>预检旧配置目录，返回逐条实例迁移报告（不写库）。</summary>
    public JObject InspectDirectory(string oldDataDir)
    {
        var report = NewReport();
        if (string.IsNullOrWhiteSpace(oldDataDir) || !Directory.Exists(oldDataDir))
        {
            report["message"] = "旧面板数据目录不存在";
            report["items"] = new JArray();
            return report;
        }

        var listFile = ResolveServerListFile(oldDataDir);
        if (listFile == null)
        {
            // 目录下没有清单文件，按裸实例目录处理。
            var item = BuildFromInstanceDirectory(oldDataDir, sourceId: 0);
            report["items"] = new JArray(item);
            return report;
        }

        var items = ReadServerListItems(listFile);
        report["sourceFile"] = listFile;
        report["items"] = new JArray(items);
        return report;
    }

    /// <summary>按导入请求登记选中的旧实例，返回逐条结果。</summary>
    public JArray Import(JObject request)
    {
        var results = new JArray();
        var oldDataDir = request.Value<string>("oldDataDir");
        var oldInstanceDir = request.Value<string>("oldInstanceDir");
        var selected = request["sourceIds"]?.ToObject<List<long>>();
        var copyFiles = request.Value<bool?>("copyFiles") ?? false;

        List<JObject> items;
        if (!string.IsNullOrWhiteSpace(oldInstanceDir) && Directory.Exists(oldInstanceDir))
        {
            items = [BuildFromInstanceDirectory(oldInstanceDir, sourceId: 0)];
        }
        else if (!string.IsNullOrWhiteSpace(oldDataDir) && Directory.Exists(oldDataDir))
        {
            var listFile = ResolveServerListFile(oldDataDir);
            items = listFile == null
                ? [BuildFromInstanceDirectory(oldDataDir, sourceId: 0)]
                : ReadServerListItems(listFile);
        }
        else
        {
            results.Add(ImportResult(null, "", "failed", "旧面板目录不存在，无法导入"));
            return results;
        }

        foreach (var item in items)
        {
            var sourceId = item.Value<long>("sourceId");
            if (selected != null && selected.Count > 0 && !selected.Contains(sourceId))
                continue;

            try
            {
                var server = BuildServerInfo(item);
                var existing = IConfigBase.ServerList.GetServerList();
                if (existing.Any(s => string.Equals(s.Name, server.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    var merged = new JArray(item["warnings"] ?? new JArray());
                    merged.Add("已存在同名实例，导入后需在面板内重命名");
                    item["warnings"] = merged;
                }

                // 实例目录不存在时不强行复制文件，登记到新默认目录占位，由用户后续放置。
                if (!Directory.Exists(server.Base))
                {
                    server.Base = NewInstanceDir();
                    Directory.CreateDirectory(server.Base);
                }
                else if (copyFiles)
                {
                    server.Base = CopyInstanceDirectory(server.Base, out var copied);
                    if (!copied)
                        _logger.LogWarning("旧实例目录复制失败，保留原位路径: {Base}", server.Base);
                }

                var newId = IConfigBase.ServerList.GenerateServerId();
                server.ID = (int)newId;
                if (IConfigBase.ServerList.CreateServer(server))
                {
                    results.Add(ImportResult(sourceId, server.Name, "imported", $"已登记为实例 ID {newId}"));
                }
                else
                {
                    results.Add(ImportResult(sourceId, server.Name, "skipped", "实例 ID 冲突，已跳过"));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "迁移实例失败: {Name}", item.Value<string>("name"));
                results.Add(ImportResult(sourceId, item.Value<string>("name") ?? "", "failed", ex.Message));
            }
        }

        return results;
    }

    // ---- 解析与映射 ----

    private List<JObject> ReadServerListItems(string listFile)
    {
        var items = new List<JObject>();
        JArray? arr;
        try
        {
            var content = File.ReadAllText(listFile);
            arr = string.IsNullOrWhiteSpace(content) ? new JArray() : JArray.Parse(content);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "旧清单文件解析失败: {File}", listFile);
            return items;
        }

        for (var i = 0; i < arr.Count; i++)
        {
            if (arr[i] is not JObject old) continue;
            var sourceId = old["ID"]?.Value<long?>() ?? i;
            items.Add(BuildFromOldObject(old, sourceId));
        }

        return items;
    }

    private JObject BuildFromOldObject(JObject old, long sourceId)
    {
        var warnings = new JArray();
        var removed = new JArray();

        foreach (var key in old.Properties().Select(p => p.Name).ToList())
        {
            if (RemovedModuleKeys.Any(r => key.Contains(r, StringComparison.OrdinalIgnoreCase)))
                removed.Add(key);
        }

        var name = old.Value<string>("Name")?.Trim();
        var baseDir = old.Value<string>("Base")?.Trim();
        var core = old.Value<string>("Core")?.Trim() ?? "";
        var java = old.Value<string>("Java")?.Trim() ?? "java";
        var worldPath = old.Value<string>("WorldPath")?.Trim() ?? "world";
        var args = old.Value<string>("Args")?.Trim() ?? "";
        var launchMode = IsNoneOrEmpty(java) ? "custom" : "java";

        if (string.IsNullOrWhiteSpace(name)) name = $"迁移实例 {sourceId}";
        if (string.IsNullOrWhiteSpace(baseDir)) warnings.Add("缺少实例工作目录 Base");

        var baseExists = !string.IsNullOrWhiteSpace(baseDir) && Directory.Exists(baseDir);
        if (!baseExists) warnings.Add("实例工作目录不存在，文件需手动放置");

        var scriptFiles = baseExists ? DetectScriptFiles(baseDir) : [];
        var guardFiles = baseExists ? DetectGuardFiles(baseDir) : [];
        var externalRefs = ExtractExternalRefs(baseDir, args);
        if (externalRefs.Count > 0)
            warnings.Add("启动命令引用了实例目录外的进程/文件，需在新环境手动保留: " + string.Join("、", externalRefs));

        var coreExists = CheckCore(baseDir, core, baseExists);
        if (!coreExists && !IsNoneOrEmpty(core)) warnings.Add("核心文件未在实例目录内找到");

        var javaOk = CheckJava(java);
        if (!javaOk) warnings.Add("Java 路径不可用，导入后需重新选择 Java");

        if (launchMode == "custom" && string.IsNullOrWhiteSpace(args))
            warnings.Add("自定义启动命令为空");

        var worldExists = !baseExists || Directory.Exists(Path.Combine(baseDir!, worldPath));
        if (baseExists && !worldExists) warnings.Add("世界存档目录未找到");

        return new JObject
        {
            ["sourceId"] = sourceId,
            ["name"] = name,
            ["base"] = baseDir,
            ["core"] = core,
            ["java"] = java,
            ["args"] = args,
            ["launchMode"] = launchMode,
            ["scriptFiles"] = new JArray(scriptFiles),
            ["guardFiles"] = new JArray(guardFiles),
            ["externalGuardRefs"] = new JArray(externalRefs),
            ["autoRestart"] = old["AutoRestart"]?.Value<bool?>() ?? false,
            ["forceAutoRestart"] = old["ForceAutoRestart"]?.Value<bool?>() ?? true,
            ["forceExitDelay"] = old["ForceExitDelay"]?.Value<int?>() ?? 10,
            ["baseExists"] = baseExists,
            ["coreExists"] = coreExists,
            ["javaOk"] = javaOk,
            ["worldExists"] = worldExists,
            ["warnings"] = warnings,
            ["removedKeys"] = removed,
            ["old"] = old,
        };
    }

    private JObject BuildFromInstanceDirectory(string instanceDir, long sourceId)
    {
        var warnings = new JArray();
        var name = Path.GetFileName(instanceDir.TrimEnd(Path.DirectorySeparatorChar));
        var baseExists = Directory.Exists(instanceDir);

        // 裸目录：尝试探测核心 jar，世界目录按常见名。
        var core = DetectCoreInDirectory(instanceDir);
        var coreExists = !string.IsNullOrWhiteSpace(core);
        if (!coreExists) warnings.Add("未在目录内探测到核心 jar");

        var scriptFiles = DetectScriptFiles(instanceDir);
        var guardFiles = DetectGuardFiles(instanceDir);
        var launchMode = !coreExists && scriptFiles.Count > 0 ? "custom" : "java";

        var worldExists = Directory.Exists(Path.Combine(instanceDir, "world")) ||
                          Directory.Exists(Path.Combine(instanceDir, "world_nether"));
        if (!worldExists) warnings.Add("世界存档目录未找到");

        return new JObject
        {
            ["sourceId"] = sourceId,
            ["name"] = name,
            ["base"] = instanceDir,
            ["core"] = core,
            ["java"] = "java",
            ["args"] = "",
            ["launchMode"] = launchMode,
            ["scriptFiles"] = new JArray(scriptFiles),
            ["guardFiles"] = new JArray(guardFiles),
            ["externalGuardRefs"] = new JArray(),
            ["autoRestart"] = false,
            ["forceAutoRestart"] = true,
            ["forceExitDelay"] = 10,
            ["baseExists"] = baseExists,
            ["coreExists"] = coreExists,
            ["javaOk"] = true,
            ["worldExists"] = worldExists,
            ["warnings"] = warnings,
            ["removedKeys"] = new JArray(),
            ["old"] = new JObject(),
        };
    }

    private McServerInfo.ServerInfo BuildServerInfo(JObject item)
    {
        var old = item["old"] as JObject ?? new JObject();
        var sourceId = item.Value<long>("sourceId");

        string GetString(string key, string fallback) =>
            old.Value<string>(key)?.Trim() is { Length: > 0 } v ? v : fallback;

        var name = item.Value<string>("name") ?? $"迁移实例 {sourceId}";
        var baseDir = item.Value<string>("base") ?? "";
        var core = item.Value<string>("core") ?? "";
        var java = NormalizeJava(item.Value<string>("java") ?? "java");
        var backupPath = NormalizeBackup(GetString("BackupPath", "MaioKc://Backup/Instance"));

        var server = new McServerInfo.ServerInfo
        {
            ID = 0,
            Name = name,
            Tags = old["Tags"]?.ToObject<List<string>>() ?? [],
            ExpireTime = old["ExpireTime"]?.Value<DateTime?>(),
            Base = baseDir,
            Java = java,
            Core = core,
            MinM = old["MinM"]?.Value<int?>() ?? 1024,
            MaxM = old["MaxM"]?.Value<int?>() ?? 2048,
            Args = GetString("Args", ""),
            ForceExitDelay = old["ForceExitDelay"]?.Value<int?>() ?? 10,
            // 旧 MSL 皮肤站地址不迁移，皮肤源由新面板统一配置。
            YggdrasilApiAddr = "",
            StopCommand = GetString("StopCommand", "stop"),
            BackupMaxCount = old["BackupMaxCount"]?.Value<int?>() ?? 20,
            BackupDelay = old["BackupDelay"]?.Value<int?>() ?? 10,
            BackupPath = backupPath,
            AllowOriginASCIIColors = old["AllowOriginASCIIColors"]?.Value<bool?>() ?? true,
            EnablePty = old["EnablePty"]?.Value<bool?>() ?? false,
            MonitorPlayers = old["MonitorPlayers"]?.Value<bool?>() ?? true,
            AutoRestart = old["AutoRestart"]?.Value<bool?>() ?? false,
            ForceAutoRestart = old["ForceAutoRestart"]?.Value<bool?>() ?? true,
            RunOnStartup = old["RunOnStartup"]?.Value<bool?>() ?? false,
            IgnoreEula = old["IgnoreEula"]?.Value<bool?>() ?? false,
            ForceJvmUTF8 = old["ForceJvmUTF8"]?.Value<bool?>() ?? false,
            InputEncoding = GetString("InputEncoding", "utf-8"),
            OutputEncoding = GetString("OutputEncoding", "utf-8"),
            FileEncoding = GetString("FileEncoding", "utf-8"),
            ServerPropertiesPath = GetString("ServerPropertiesPath", "server.properties"),
            PluginsPath = GetString("PluginsPath", "plugins"),
            ModsPath = GetString("ModsPath", "mods"),
            WorldPath = GetString("WorldPath", "world"),
            RegionPath = GetString("RegionPath", "region"),
            RconMode = GetString("RconMode", "off"),
        };

        return server;
    }

    // ---- 预检辅助 ----

    private static bool CheckCore(string? baseDir, string core, bool baseExists)
    {
        if (IsNoneOrEmpty(core) || !baseExists || string.IsNullOrWhiteSpace(baseDir)) return true;
        if (core.StartsWith('@')) // Forge args 引用
            return true;
        var rel = core.Replace('\\', '/').TrimStart('/');
        return File.Exists(Path.Combine(baseDir, rel));
    }

    private static bool CheckJava(string? java)
    {
        if (string.IsNullOrWhiteSpace(java) || java == "java" || java == "none") return true;
        if (ManagedJavaPrefix.IsMatch(java)) return true; // 托管版本，随面板 JDK 管理
        return File.Exists(java);
    }

    private static string DetectCoreInDirectory(string dir)
    {
        if (!Directory.Exists(dir)) return "";
        var jar = Directory.GetFiles(dir, "*.jar", SearchOption.TopDirectoryOnly)
            .OrderBy(Path.GetFileName)
            .FirstOrDefault();
        return jar == null ? "" : Path.GetFileName(jar);
    }

    /// <summary>探测启动脚本与 Forge/NeoForge 参数文件（.sh/.bat/*args*.txt），返回相对路径。</summary>
    private static List<string> DetectScriptFiles(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return [];
        var scripts = Directory.GetFiles(dir, "*.sh", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(dir, "*.bat", SearchOption.AllDirectories))
            .Concat(Directory.GetFiles(dir, "*args*.txt", SearchOption.AllDirectories))
            .Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/'))
            .Where(rel => !rel.StartsWith("libraries/"))
            .OrderBy(rel => rel)
            .Take(20);
        return [.. scripts];
    }

    /// <summary>探测实例目录内的守护/补丁载体：agent、patch、wrapper、guard、watchdog 脚本或 Python 包装。</summary>
    private static List<string> DetectGuardFiles(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return [];
        var names = new[] { "agent", "patch", "wrapper", "guard", "watchdog" };
        var files = Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories)
            .Select(f => new { Full = f, Rel = Path.GetRelativePath(dir, f).Replace('\\', '/') })
            .Where(x => !x.Rel.StartsWith("libraries/"))
            .Where(x =>
                x.Rel.EndsWith(".py", StringComparison.OrdinalIgnoreCase) ||
                names.Any(n => Path.GetFileName(x.Rel).Contains(n, StringComparison.OrdinalIgnoreCase)))
            .Select(x => x.Rel)
            .OrderBy(rel => rel)
            .Take(20);
        return [.. files];
    }

    /// <summary>从启动命令里解析实例目录外引用的进程/文件（javaagent、绝对路径），供迁移提示手动保留。</summary>
    private static List<string> ExtractExternalRefs(string? baseDir, string? args)
    {
        var refs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(args)) return [];

        var agentMatches = Regex.Matches(args, @"-javaagent:([^\s=]+)");
        foreach (Match m in agentMatches) refs.Add(m.Groups[1].Value);

        var pathMatches = Regex.Matches(args, @"(?:^|\s)(~/[^\s]+|/[^\s]+|[A-Za-z]:[\\/][^\s]+)");
        foreach (Match m in pathMatches) refs.Add(m.Groups[1].Value);

        var root = string.IsNullOrWhiteSpace(baseDir) ? null : Path.GetFullPath(baseDir);
        var result = new List<string>();
        foreach (var raw in refs)
        {
            var token = raw.Trim().TrimStart('"', '\'');
            if (string.IsNullOrWhiteSpace(token)) continue;
            if (root == null) { result.Add(token); continue; }
            try
            {
                var full = token.StartsWith("~", StringComparison.Ordinal)
                    ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + token.Substring(1)
                    : Path.GetFullPath(token);
                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) result.Add(token);
            }
            catch
            {
                result.Add(token);
            }
        }
        return result.Distinct(StringComparer.OrdinalIgnoreCase).Take(10).ToList();
    }

    private static string NormalizeJava(string java) =>
        ManagedJavaPrefix.Replace(java, "MaioKc://Java/");

    private static string NormalizeBackup(string backup) =>
        ManagedBackupPrefix.Replace(backup, "MaioKc://Backup/");

    private static bool IsNoneOrEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("none", StringComparison.OrdinalIgnoreCase);

    private string? ResolveServerListFile(string oldDataDir) =>
        ServerListFileNames
            .Select(name => Path.Combine(oldDataDir, name))
            .FirstOrDefault(File.Exists);

    private string CopyInstanceDirectory(string sourceDir, out bool copied)
    {
        copied = false;
        var newDir = NewInstanceDir();
        try
        {
            CopyDirectoryRecursive(sourceDir, newDir);
            copied = true;
            return newDir;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "复制实例目录失败: {Source}", sourceDir);
            return sourceDir;
        }
    }

    private static string NewInstanceDir() =>
        Path.Combine(IConfigBase.GetAppDataPath(), "Servers", Guid.NewGuid().ToString("N"));

    private static void CopyDirectoryRecursive(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, dir)));
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(source, file);
            File.Copy(file, Path.Combine(target, rel), true);
        }
    }

    private static JObject NewReport() => new()
    {
        ["message"] = "OK",
        ["sourceFile"] = "",
        ["items"] = new JArray(),
    };

    private static JObject ImportResult(long? sourceId, string name, string status, string message) => new()
    {
        ["sourceId"] = sourceId,
        ["name"] = name,
        ["status"] = status,
        ["message"] = message,
    };
}
