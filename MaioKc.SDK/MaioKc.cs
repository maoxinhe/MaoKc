namespace MaioKc.SDK;

/// <summary>
/// 插件访问宿主能力的静态门面。插件代码通过本类的静态成员读取配置、写日志、下载文件、
/// 发起 HTTP 请求、管理后台任务与订阅全局事件。所有属性在插件初始化前由宿主注入完成，
/// 插件不要自行调用 <see cref="Initialize"/>。
/// </summary>
public static class MaioKc
{
    /// <summary>宿主配置与插件独立配置读写入口。</summary>
    public static Interfaces.IMaioKcConfig Config { get; private set; } = null!;

    /// <summary>宿主日志记录器，按级别写 Info / Warn / Error / Debug 日志。</summary>
    public static Interfaces.IMaioKcLogger Logger { get; private set; } = null!;

    /// <summary>异步文件下载器，支持进度回调。</summary>
    public static Interfaces.IDownloadService Downloader { get; private set; } = null!;

    /// <summary>宿主 HTTP 客户端，发起 GET/POST 请求并取得统一响应。</summary>
    public static Interfaces.IMaioKcHttp Http { get; private set; } = null!;

    /// <summary>全局后台任务管理器，用于创建、更新进度、标记成功或失败的长任务。</summary>
    public static IServices.IBackgroundTaskManager Tasks { get; private set; } = null!;

    /// <summary>全局事件总线，订阅服务器生命周期、备份、FRP、定时任务等宿主事件。</summary>
    public static Interfaces.IMaioKcEvents Events { get; private set; } = null!;

    /// <summary>由宿主在启动时注入各能力实现，插件无需也不应调用。</summary>
    public static void Initialize(
        Interfaces.IMaioKcConfig config,
        Interfaces.IMaioKcLogger logger,
        Interfaces.IDownloadService downloader,
        Interfaces.IMaioKcHttp http,
        IServices.IBackgroundTaskManager tasks,
        Interfaces.IMaioKcEvents events)
    {
        Config ??= config;
        Logger ??= logger;
        Downloader ??= downloader;
        Http ??= http;
        Tasks ??= tasks;
        Events ??= events;
    }
}
