using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MaioKc.SDK.Models.Node
{
    /// <summary>
    /// 节点向云端注册中心注册 / 上报心跳的请求体。
    /// 节点 ID 取本机可达地址（IP:端口），由监听地址与本机内网 IPv4 解析得到。
    /// </summary>
    public class RegisterNodeRequest
    {
        /// <summary>节点 ID（本机可达地址 host:port）。</summary>
        [Required(ErrorMessage = "节点标识不能为空")]
        public string NodeId { get; set; } = string.Empty;

        /// <summary>节点显示名称。</summary>
        public string NodeName { get; set; } = string.Empty;

        /// <summary>当前可达端点（公网地址）；走中继时可为空。</summary>
        public string Endpoint { get; set; } = string.Empty;

        /// <summary>端点类型：public 直连公网 / relay 中继。</summary>
        public string EndpointType { get; set; } = "relay";

        /// <summary>逗号分隔的节点标签。</summary>
        public string Tags { get; set; } = string.Empty;

        /// <summary>节点协议版本。</summary>
        public int ProtocolVersion { get; set; }

        /// <summary>附加元信息（版本、主机名、系统等）。</summary>
        public Dictionary<string, string>? Meta { get; set; }
    }

    /// <summary>
    /// 主节点凭子节点地址（IP:端口）向注册中心解析在线状态与可达端点的响应。
    /// </summary>
    public class ResolveNodeResponse
    {
        public string NodeId { get; set; } = string.Empty;
        public bool Online { get; set; }
        public string NodeName { get; set; } = string.Empty;
        public string Endpoint { get; set; } = string.Empty;
        public string EndpointType { get; set; } = "relay";
        public string Tags { get; set; } = string.Empty;
        public int ProtocolVersion { get; set; }
        public long LastSeen { get; set; }
        public Dictionary<string, string>? Meta { get; set; }
    }

    /// <summary>
    /// 主节点发起绑定校验请求：校验子节点密钥匹配且在线。
    /// </summary>
    public class BindNodeRequest
    {
        /// <summary>主节点自身地址（host:port）。</summary>
        [Required(ErrorMessage = "主节点标识不能为空")]
        public string MasterNodeId { get; set; } = string.Empty;

        /// <summary>待绑定子节点地址（host:port）。</summary>
        [Required(ErrorMessage = "子节点标识不能为空")]
        public string SlaveNodeId { get; set; } = string.Empty;

        /// <summary>子节点的 64 位配对密钥（明文，仅用于本次校验）。</summary>
        [Required(ErrorMessage = "配对密钥不能为空")]
        public string Secret { get; set; } = string.Empty;
    }

    /// <summary>绑定校验通过后返回的子节点可达信息。</summary>
    public class BindNodeResponse
    {
        public string NodeId { get; set; } = string.Empty;
        public bool Online { get; set; }
        public string NodeName { get; set; } = string.Empty;
        public string Endpoint { get; set; } = string.Empty;
        public string EndpointType { get; set; } = "relay";
        public string Tags { get; set; } = string.Empty;
        public int ProtocolVersion { get; set; }
        public long LastSeen { get; set; }
    }
}
