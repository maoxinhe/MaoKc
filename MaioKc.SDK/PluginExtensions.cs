using Microsoft.AspNetCore.Builder;
using MaioKc.SDK.Attributes;

namespace MaioKc.SDK;

public static class PluginExtensions
{
    /// <summary>获取当前插件的独立配置读写入口，配置与插件 Id 绑定，互不影响。</summary>
    public static Interfaces.IPluginConfigBridge Config(this IPlugin plugin)
    {
        return MaioKc.Config.GetPluginConfig(plugin.Id);
    }

    /// <summary>
    /// 为 Minimal API 路由端点声明所允许的降权 Token 权限范围（Scope）
    /// </summary>
    public static TBuilder AllowTokenScope<TBuilder>(this TBuilder builder, params string[] allowedScopes)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.Add(endpointBuilder =>
        {
            endpointBuilder.Metadata.Add(new AllowTokenScopeAttribute(allowedScopes));
        });
        return builder;
    }
}