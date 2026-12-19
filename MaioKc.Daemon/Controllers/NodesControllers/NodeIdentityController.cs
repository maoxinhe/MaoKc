using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MaioKc.Daemon.Services.NodeServices;
using MaioKc.SDK.Models;

namespace MaioKc.Daemon.Controllers.NodesControllers
{
    /// <summary>节点设备身份与 64 位配对密钥管理。</summary>
    [ApiController]
    [Route("api/node")]
    public class NodeIdentityController : ControllerBase
    {
        private readonly NodeIdentityStore _identity;

        public NodeIdentityController(NodeIdentityStore identity) => _identity = identity;

        /// <summary>读取本节点地址（IP:端口）、配对密钥与注册中心配置。</summary>
        [Authorize(Roles = "admin")]
        [HttpGet("identity")]
        public IActionResult GetIdentity()
        {
            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = "获取成功",
                Data = new
                {
                    nodeId = _identity.NodeId,
                    secret = _identity.Secret,
                    registryEnabled = _identity.RegistryEnabled,
                    registryBaseUrl = _identity.RegistryBaseUrl,
                    publicEndpoint = _identity.PublicEndpoint,
                    meta = _identity.BuildMeta()
                }
            });
        }

        /// <summary>重置 64 位配对密钥并持久化。</summary>
        [Authorize(Roles = "admin")]
        [HttpPost("identity/reset-secret")]
        public IActionResult ResetSecret()
        {
            var secret = _identity.ResetSecret();
            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = "配对密钥已重置",
                Data = new { nodeId = _identity.NodeId, secret }
            });
        }
    }
}
