using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Threading;

namespace MaioKc.Daemon.Hubs;

[Authorize(Roles = "admin")]
public class SystemMonitorHub : Hub
{
    public const string GroupName = "SystemMonitorClients";

    private static int _connectionCount;

    /// <summary>当前已订阅监控的连接数，供后台 Worker 判断是否需要采集与广播。</summary>
    public static int ConnectionCount => _connectionCount;

    public override Task OnConnectedAsync()
    {
        Interlocked.Increment(ref _connectionCount);
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        Interlocked.Decrement(ref _connectionCount);
        return base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// 订阅监控数据
    /// </summary>
    public async Task JoinMonitor()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName);
    }

    /// <summary>
    /// 取消订阅
    /// </summary>
    public async Task LeaveMonitor()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName);
    }
}
