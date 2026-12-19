using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using MaioKc.Daemon.Utils;
using MaioKc.Daemon.Utils.ConfigUtils;

namespace MaioKc.Daemon.Services.NodeServices;

/// <summary>
/// 节点身份持久化：节点 ID 取本机可达地址（IP:Port），64 位配对密钥存于本地配置。
/// 注册中心地址为空时不启用云端上报，节点回退现有直连模式。
/// </summary>
public class NodeIdentityStore
{
    private const string KeySecret = "DeviceSecret";
    private const string KeyRegistryUrl = "RegistryBaseUrl";
    private const string KeyPublicEndpoint = "PublicBaseUrl";

    public bool RegistryEnabled => !string.IsNullOrWhiteSpace(RegistryBaseUrl);

    /// <summary>节点 ID，取本机可达地址（IP:Port）。</summary>
    public string NodeId => ResolveLocalEndpoint();

    /// <summary>64 位配对密钥，读取时确保已生成。</summary>
    public string Secret => EnsureSecret();

    public string RegistryBaseUrl => (IConfigBase.Config.ReadConfigKey(KeyRegistryUrl)?.ToString() ?? string.Empty).TrimEnd('/');

    public string PublicEndpoint => (IConfigBase.Config.ReadConfigKey(KeyPublicEndpoint)?.ToString() ?? string.Empty).TrimEnd('/');

    /// <summary>解析本机可达端点（host:port）：优先使用配置的公网地址，否则取本机内网 IPv4 与监听端口。</summary>
    public string ResolveLocalEndpoint()
    {
        if (!string.IsNullOrWhiteSpace(PublicEndpoint))
        {
            if (Uri.TryCreate(PublicEndpoint, UriKind.Absolute, out var publicUri))
            {
                var publicHost = publicUri.Host;
                var hasExplicitPort = publicUri.IsDefaultPort == false;
                return hasExplicitPort ? $"{publicHost}:{publicUri.Port}" : publicHost;
            }
            return PublicEndpoint.TrimEnd('/');
        }

        var host = (IConfigBase.Config.ReadConfigKey("listenHost")?.ToString() ?? string.Empty).Trim();
        var port = (IConfigBase.Config.ReadConfigKey("listenPort")?.ToString() ?? "3888").Trim();
        if (string.IsNullOrWhiteSpace(port)) port = "3888";
        if (string.IsNullOrWhiteSpace(host) || host is "0.0.0.0" or "*" or "localhost")
        {
            host = GetLocalIPv4();
        }
        return $"{host}:{port}";
    }

    private static string GetLocalIPv4()
    {
        try
        {
            var hostName = Dns.GetHostName();
            var addrs = Dns.GetHostAddresses(hostName)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                .Select(a => a)
                .ToList();

            // 优先私有内网地址（RFC1918），排除链路本地 169.254.x。
            bool IsPrivate(IPAddress ip)
            {
                var b = ip.GetAddressBytes();
                return b[0] == 10 ||
                       (b[0] == 172 && b[1] is >= 16 and <= 31) ||
                       (b[0] == 192 && b[1] == 168);
            }
            bool IsLinkLocal(IPAddress ip)
            {
                var b = ip.GetAddressBytes();
                return b[0] == 169 && b[1] == 254;
            }

            var privateAddr = addrs.FirstOrDefault(IsPrivate);
            if (privateAddr != null) return privateAddr.ToString();

            var usable = addrs.FirstOrDefault(a => !IsLinkLocal(a));
            return usable?.ToString() ?? "127.0.0.1";
        }
        catch
        {
            return "127.0.0.1";
        }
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
