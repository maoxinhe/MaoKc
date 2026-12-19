using System.Collections.Concurrent;
using System.Text.Json;
using MaioKc.SDK.Models.Node;

namespace MaioKc.Registry.Services
{
    /// <summary>注册中心持久化节点记录（内部实体，不对外暴露密钥哈希）。</summary>
    public class RegistryEntry
    {
        public string NodeId { get; set; } = string.Empty;
        public string NodeName { get; set; } = string.Empty;
        public string Endpoint { get; set; } = string.Empty;
        public string EndpointType { get; set; } = "relay";
        public string Tags { get; set; } = string.Empty;
        public int ProtocolVersion { get; set; }
        public Dictionary<string, string>? Meta { get; set; }
        public string SecretHash { get; set; } = string.Empty;
        public long RegisteredAt { get; set; }
        public long LastSeen { get; set; }
    }

    /// <summary>
    /// 节点注册中心存储：JSON 文件持久化 + 内存缓存，BCrypt 校验 64 位配对密钥。
    /// 低并发单机部署，变更即时落盘。
    /// </summary>
    public class RegistryStore
    {
        private readonly ConcurrentDictionary<string, RegistryEntry> _nodes = new(StringComparer.OrdinalIgnoreCase);
        private readonly string _dataPath;
        private readonly long _heartbeatTimeoutSeconds;
        private readonly object _writeLock = new();
        private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

        public RegistryStore(IConfiguration config)
        {
            _dataPath = config["Registry:DataPath"] ?? "registry-data/nodes.json";
            _heartbeatTimeoutSeconds = long.TryParse(config["Registry:HeartbeatTimeoutSeconds"], out var t) ? t : 60;
            Load();
        }

        private static long NowSec => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        private void Load()
        {
            try
            {
                if (!File.Exists(_dataPath)) return;
                var json = File.ReadAllText(_dataPath);
                var entries = JsonSerializer.Deserialize<List<RegistryEntry>>(json);
                if (entries == null) return;
                foreach (var e in entries) _nodes[e.NodeId] = e;
            }
            catch
            {
                // 损坏文件不阻断启动，内存态从空集重建。
            }
        }

        private void Persist()
        {
            lock (_writeLock)
            {
                var dir = Path.GetDirectoryName(_dataPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(_dataPath, JsonSerializer.Serialize(_nodes.Values.ToList(), JsonOpts));
            }
        }

        public bool IsOnline(RegistryEntry e) => NowSec - e.LastSeen <= _heartbeatTimeoutSeconds;

        /// <summary>注册或心跳上报。新节点登记密钥哈希；已存在节点校验密钥后更新信息。</summary>
        public (RegistryEntry? Entry, string? Error) Register(RegisterNodeRequest req, string secret)
        {
            if (string.IsNullOrWhiteSpace(req.NodeId)) return (null, "节点标识不能为空");
            if (string.IsNullOrWhiteSpace(secret)) return (null, "配对密钥不能为空");

            if (_nodes.TryGetValue(req.NodeId, out var existing))
            {
                if (!BCrypt.Net.BCrypt.Verify(secret, existing.SecretHash))
                    return (null, "配对密钥与已登记节点不匹配");

                existing.NodeName = req.NodeName;
                existing.Endpoint = req.Endpoint;
                existing.EndpointType = string.IsNullOrWhiteSpace(req.EndpointType) ? "relay" : req.EndpointType;
                existing.Tags = req.Tags;
                existing.ProtocolVersion = req.ProtocolVersion;
                existing.Meta = req.Meta;
                existing.LastSeen = NowSec;
                Persist();
                return (existing, null);
            }

            var entry = new RegistryEntry
            {
                NodeId = req.NodeId,
                NodeName = req.NodeName,
                Endpoint = req.Endpoint,
                EndpointType = string.IsNullOrWhiteSpace(req.EndpointType) ? "relay" : req.EndpointType,
                Tags = req.Tags,
                ProtocolVersion = req.ProtocolVersion,
                Meta = req.Meta,
                SecretHash = BCrypt.Net.BCrypt.HashPassword(secret, workFactor: 11),
                RegisteredAt = NowSec,
                LastSeen = NowSec
            };
            _nodes[entry.NodeId] = entry;
            Persist();
            return (entry, null);
        }

        /// <summary>按节点 ID 解析在线状态与可达端点。</summary>
        public (RegistryEntry? Entry, string? Error) Resolve(string nodeId)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return (null, "节点标识不能为空");
            if (!_nodes.TryGetValue(nodeId, out var e)) return (null, "节点不存在或尚未注册");
            return (e, null);
        }

        /// <summary>绑定校验：子节点存在、密钥匹配且在线。</summary>
        public (RegistryEntry? Entry, string? Error) VerifyBind(string masterNodeId, string slaveNodeId, string secret)
        {
            if (string.IsNullOrWhiteSpace(masterNodeId)) return (null, "主节点标识不能为空");
            if (string.IsNullOrWhiteSpace(slaveNodeId)) return (null, "子节点标识不能为空");
            if (string.IsNullOrWhiteSpace(secret)) return (null, "配对密钥不能为空");
            if (!_nodes.TryGetValue(slaveNodeId, out var slave)) return (null, "子节点不存在或尚未注册");
            if (!BCrypt.Net.BCrypt.Verify(secret, slave.SecretHash)) return (null, "配对密钥错误");
            if (!IsOnline(slave)) return (null, "子节点当前不在线，请确认其已启动并接入注册中心");
            return (slave, null);
        }

        public static ResolveNodeResponse ToResolve(RegistryStore store, RegistryEntry e) => new()
        {
            NodeId = e.NodeId,
            Online = store.IsOnline(e),
            NodeName = e.NodeName,
            Endpoint = e.Endpoint,
            EndpointType = e.EndpointType,
            Tags = e.Tags,
            ProtocolVersion = e.ProtocolVersion,
            LastSeen = e.LastSeen,
            Meta = e.Meta
        };
    }
}
