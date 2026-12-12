using System.Net;
using MaioKc.Daemon.Utils.ConfigUtils;

namespace MaioKc.Daemon.Middleware;

public class BlockLoopbackMiddleware
{
    private readonly RequestDelegate _next;

    public BlockLoopbackMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var remoteIp = context.Connection.RemoteIpAddress ?? IPAddress.Loopback;

        // 内置 Daemon 必须允许 Desktop 通过 localhost 访问，忽略旧的防火墙配置。
        bool isEmbeddedDaemon = string.Equals(
            Environment.GetEnvironmentVariable("MaioKc_EMBEDDED_DAEMON"),
            "true",
            StringComparison.OrdinalIgnoreCase);

        if (!isEmbeddedDaemon &&
            IPAddress.IsLoopback(remoteIp) &&
            ((bool?)IConfigBase.Config.ReadConfig()["fireWallBanLocalAddr"] ?? false))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";

            var response = new
            {
                code = 403,
                message = "Access from localhost is forbidden. (禁止本机回环访问)"
            };

            await context.Response.WriteAsJsonAsync(response);

            // 拦截请求
            return;
        }

        await _next(context);
    }
}
