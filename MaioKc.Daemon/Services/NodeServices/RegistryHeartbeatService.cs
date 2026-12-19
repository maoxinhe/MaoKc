using MaioKc.Daemon.Services.NodeServices;
using MaioKc.Daemon.Utils;
using MaioKc.SDK.Models.Node;

namespace MaioKc.Daemon.Services.NodeServices;

/// <summary>
/// 周期向云端注册中心上报节点在线状态与可达端点；未配置注册中心时静默跳过。
/// </summary>
public class RegistryHeartbeatService : BackgroundService
{
    private readonly NodeIdentityStore _identity;
    private readonly ILogger<RegistryHeartbeatService> _logger;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    public RegistryHeartbeatService(NodeIdentityStore identity, ILogger<RegistryHeartbeatService> logger)
    {
        _identity = identity;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_identity.RegistryEnabled)
        {
            _logger.LogInformation("[Registry] 未配置注册中心地址，跳过节点注册上报。");
            return;
        }

        // 启动后先上报一次，随后按周期心跳。
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReportAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "[Registry] 节点注册上报失败，将在下一周期重试。");
            }
            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task ReportAsync(CancellationToken cancellationToken)
    {
        var payload = new RegisterNodeRequest
        {
            NodeId = _identity.NodeId,
            NodeName = Environment.MachineName,
            Endpoint = _identity.PublicEndpoint,
            EndpointType = string.IsNullOrWhiteSpace(_identity.PublicEndpoint) ? "relay" : "public",
            Tags = string.Empty,
            ProtocolVersion = JwtUtils.NodeProtocolVersion,
            Meta = _identity.BuildMeta()
        };

        var headers = new Dictionary<string, string> { ["x-node-secret"] = _identity.Secret };
        var res = await GeneralApi.PostAsync(
            $"{_identity.RegistryBaseUrl}/api/registry/register",
            HttpService.PostContentType.Json,
            payload,
            headers,
            TimeSpan.FromSeconds(8));

        if (!res.IsSuccessStatusCode)
            _logger.LogWarning("[Registry] 注册上报返回 HTTP {Status}：{Body}", res.StatusCode, res.Content);
    }
}
