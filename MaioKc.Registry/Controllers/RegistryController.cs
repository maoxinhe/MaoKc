using Microsoft.AspNetCore.Mvc;
using MaioKc.SDK.Models;
using MaioKc.SDK.Models.Node;
using MaioKc.Registry.Services;

namespace MaioKc.Registry.Controllers
{
    [ApiController]
    [Route("api/registry")]
    public class RegistryController : ControllerBase
    {
        private readonly RegistryStore _store;

        public RegistryController(RegistryStore store) => _store = store;

        /// <summary>节点注册 / 上线心跳。64 位密钥通过 x-node-secret 请求头携带。</summary>
        [HttpPost("register")]
        [HttpPost("heartbeat")]
        public IActionResult Register([FromBody] RegisterNodeRequest req, [FromHeader(Name = "x-node-secret")] string? secret)
        {
            var (entry, error) = _store.Register(req, secret ?? string.Empty);
            if (error != null) return BadRequest(new ApiResponse<object> { Code = 400, Message = error });

            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = "注册成功",
                Data = RegistryStore.ToResolve(_store, entry!)
            });
        }

        /// <summary>主节点凭子节点 ID 解析在线状态与可达端点。</summary>
        [HttpGet("resolve")]
        public IActionResult Resolve([FromQuery] string nodeId)
        {
            var (entry, error) = _store.Resolve(nodeId);
            if (error != null) return NotFound(new ApiResponse<object> { Code = 404, Message = error });

            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = "获取成功",
                Data = RegistryStore.ToResolve(_store, entry!)
            });
        }

        /// <summary>主节点发起绑定校验：子节点密钥匹配且在线后返回可达信息。</summary>
        [HttpPost("bind")]
        public IActionResult Bind([FromBody] BindNodeRequest req)
        {
            var (entry, error) = _store.VerifyBind(req.MasterNodeId, req.SlaveNodeId, req.Secret);
            if (error != null) return BadRequest(new ApiResponse<object> { Code = 400, Message = error });

            return Ok(new ApiResponse<object>
            {
                Code = 200,
                Message = "校验通过",
                Data = new BindNodeResponse
                {
                    NodeId = entry!.NodeId,
                    Online = _store.IsOnline(entry),
                    NodeName = entry.NodeName,
                    Endpoint = entry.Endpoint,
                    EndpointType = entry.EndpointType,
                    Tags = entry.Tags,
                    ProtocolVersion = entry.ProtocolVersion,
                    LastSeen = entry.LastSeen
                }
            });
        }
    }
}
