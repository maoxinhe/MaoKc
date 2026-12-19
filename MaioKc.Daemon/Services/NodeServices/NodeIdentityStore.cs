using MaioKc.Daemon.Utils;
using MaioKc.Daemon.Utils.ConfigUtils;
using Newtonsoft.Json.Linq;

namespace MaioKc.Daemon.Services.NodeServices;

/// <summary>
/// 节点设备级身份持久化：统一节点 ID 与 64 位配对密钥存于本地配置，重启、重装保持不变。
/// 注册中心地址为空时不启用云端上报，节点回退现有直连模式。
/// </summary>
public class NodeIdentityStore
{
    private const string KeyNodeId = "DeviceNodeId";
    private const string KeySecret = "DeviceSecret";
    private const string KeyRegistryUrl = "RegistryBaseUrl";
    private const string KeyPublicEndpoint = "PublicBaseUrl";

    public bool RegistryEnabled => !string.IsNullOrWhiteSpace(RegistryBaseUrl);

    /// <summary>设备级持久节点 ID（32 位无连字符 GUID），读取时确保已生成。</summary>
    public string NodeId => EnsureNodeId();

    /// <summary>64 位配对密钥，读取时确保已生成。</summary>
    public string Secret => EnsureSecret();

    public string RegistryBaseUrl => (IConfigBase.Config.ReadConfigKey(KeyRegistryUrl)?.ToString() ?? string.Empty).TrimEnd('/');

    public string PublicEndpoint => (IConfigBase.Config.ReadConfigKey(KeyPublicEndpoint)?.ToString() ?? string.Empty).TrimEnd('/');

    private static string EnsureNodeId()
    {
        var config = IConfigBase.Config.ReadConfig();
        var existing = config[KeyNodeId]?.ToString();
        if (!string.IsNullOrWhiteSpace(existing) && Guid.TryParseExact(existing, "N", out _))
            return existing;

        var nodeId = Guid.NewGuid().ToString("N");
        IConfigBase.Config.WriteConfigKey(KeyNodeId, nodeId);
        return nodeId;
    }

    private static string EnsureSecret()
    {
        var config = IConfigBase.Config.ReadConfig();
        var existing = config[KeySecret]?.ToString();
        if (!string.IsNullOrWhiteSpace(existing) && existing.Length == 64)
            return existing;

        var secret = StringServices.GenerateRandomString(64);
        IConfigBase.Config.WriteConfigKey(KeySecret, secret);
        return secret;
    }

    /// <summary>重置 64 位配对密钥并持久化。返回新密钥。</summary>
    public string ResetSecret()
    {
        var secret = StringServices.GenerateRandomString(64);
        IConfigBase.Config.WriteConfigKey(KeySecret, secret);
        return secret;
    }

    /// <summary>上报给注册中心的节点元信息。</summary>
    public Dictionary<string, string> BuildMeta() => new()
    {
        ["hostname"] = Environment.MachineName,
        ["os"] = Environment.OSVersion.Platform.ToString(),
        ["osVersion"] = Environment.OSVersion.Version.ToString(),
        ["framework"] = Environment.Version.ToString(),
        ["appVersion"] = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0"
    };
}
