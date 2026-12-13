using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace MaioKc.SDK
{
    /// <summary>
    /// 插件实现契约。一个插件类实现本接口即可被宿主 Daemon 加载。
    /// 生命周期时序：<see cref="OnLoad"/> → <see cref="OnRegisterServices"/> →
    /// <see cref="OnPluginInitialize"/> → <see cref="OnRegisterEndpoints"/>；卸载时调用 <see cref="OnUnload"/>。
    /// </summary>
    public interface IPlugin
    {
        /// <summary>
        /// 插件全局唯一标识，仅支持英文字母、数字与连字符（如 <c>my-helper</c>）。
        /// 发布后不可更改，否则宿主无法关联已有插件配置与数据。
        /// </summary>
        string Id { get; }

        /// <summary>插件在界面上展示的名称。</summary>
        string Name => "未命名插件";

        /// <summary>一句话说明插件用途与能力。</summary>
        string Description => "这个开发者很懒，什么都没写。";

        /// <summary>
        /// 插件图标路径或可访问 URL。图标应打包进插件前端资源；留空表示使用宿主默认图标。
        /// </summary>
        string Icon => "";

        /// <summary>插件版本号，使用语义化版本（如 <c>1.0.0</c>）。</summary>
        string Version => "1.0.0";

        /// <summary>本插件兼容的宿主（Daemon）最低版本号，低于该版本的宿主不应加载。</summary>
        string MinSDKVersion => "1.3.8.1";

        /// <summary>插件作者名称。</summary>
        string Developer => "猫慧云";

        /// <summary>作者主页链接（个人主页或组织主页）。</summary>
        string AuthorUrl => "https://github.com/maoxinhe";

        /// <summary>插件项目主页或源码仓库链接。</summary>
        string PluginUrl => "https://github.com/maoxinhe/MaoKc";

        /// <summary>
        /// 声明插件是否提供免登录公开页面（如对外公开的世界地图、状态大屏等）。
        /// 默认为 false。若设为 true，在管理员允许公开访问时，未登录访客才可获取本插件的前端入口。
        /// </summary>
        bool HasPublicPages => false;

        /// <summary>声明插件在多节点（主从机）架构下的支持情况。默认 <see cref="Models.Plugins.PluginMultiNodeSupport.NoTest"/>（未测试）。</summary>
        Models.Plugins.PluginMultiNodeSupport SupportsMultiNode => Models.Plugins.PluginMultiNodeSupport.NoTest;

        /// <summary>
        /// 插件加载入口。在宿主注册本插件后、注册服务前调用一次；
        /// 适合做静态资源初始化、读取插件配置等轻量准备工作。
        /// </summary>
        void OnLoad() { }

        /// <summary>插件卸载入口。宿主停止或移除本插件时调用一次，用于释放资源、停止后台任务。</summary>
        void OnUnload() { }

        /// <summary>
        /// 注册依赖注入服务。允许插件在此处向全局 IoC 容器注册 Singleton、Scoped 或 Transient 服务。
        /// </summary>
        /// <param name="services">依赖注入服务集合</param>
        void OnRegisterServices(IServiceCollection services) { }

        /// <summary>
        /// 环境初始化。服务容器已就绪，可通过 <paramref name="serviceProvider"/> 解析已注册服务并完成插件初始化。
        /// </summary>
        /// <param name="serviceProvider">全局依赖注入服务容器</param>
        void OnPluginInitialize(IServiceProvider serviceProvider) { }

        /// <summary>
        /// 注册 ASP.NET Core 路由端点。允许插件在此处挂载自己的 SignalR Hub、Minimal APIs 等 HTTP/SignalR 端点。
        /// </summary>
        /// <param name="endpoints">端点路由构建器</param>
        void OnRegisterEndpoints(IEndpointRouteBuilder endpoints) { }
    }
}
