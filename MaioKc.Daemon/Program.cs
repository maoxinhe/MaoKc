using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.StaticFiles;
using System.IO.Compression;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MaioKc.Daemon.Adapters;
using MaioKc.Daemon.Hubs;
using MaioKc.Daemon.Middleware;
using MaioKc.Daemon.Services;
using MaioKc.Daemon.Services.NodeServices;
using MaioKc.Daemon.Services.DeployServerService;
using MaioKc.Daemon.Services.InstanceServices;
using MaioKc.Daemon.Services.PluginsService;
using MaioKc.Daemon.Utils;
using MaioKc.Daemon.Utils.BackgroundTasks;
using MaioKc.Daemon.Utils.ConfigUtils;
using MaioKc.SDK.IServices;
using MaioKc.SDK.Models;
using Serilog;
using Serilog.Sinks.SystemConsole.Themes;
using System.Reflection;
using MaioKc.Daemon.Services.ResourceServices;
using MaioKc.Daemon.Services.EventService;
using MaioKc.SDK.Interfaces;

System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

Environment.SetEnvironmentVariable("DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE", "false");

var builder = WebApplication.CreateBuilder(args);

// 响应压缩：单文件发布下仍由 Kestrel 直接压 JS/CSS/字体，不依赖外层反代或 CDN 是否开启压缩
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[]
    {
        "application/javascript",
        "text/javascript",
        "application/json",
        "image/svg+xml",
        "application/font-woff2",
        "application/manifest+json"
    });
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
var appDataPath = IConfigBase.GetAppDataPath();
// 日志配置
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("System", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.AspNetCore.Hosting.Diagnostics", Serilog.Events.LogEventLevel.Warning)
    .WriteTo.Console(
        theme: AnsiConsoleTheme.Sixteen,
        outputTemplate: "{Level:w4}: {SourceContext}[{EventId}]{NewLine}      {Message:lj}{NewLine}{Exception}"
    )
    .WriteTo.File(
        path: Path.Combine(appDataPath, "Logs", "maiokc-daemon-log-.txt"),         // 存放在 Logs 文件夹下
        rollingInterval: RollingInterval.Day, // 按天生成文件
        retainedFileCountLimit: 5,            // 只保留最新 5 个文件
        outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff local}] [{Level:w4}] {SourceContext}[{EventId}] {Message:lj}{NewLine}{Exception}"
    )
    .CreateLogger();

builder.Host.UseSerilog();

// 创建临时 Logger
var bootstrapLoggerFactory = LoggerFactory.Create(logging => logging.AddSerilog());
IConfigBase.Initialize(bootstrapLoggerFactory);

MaioKc.SDK.Utils.UrlSecurityGuard.IsSsrfProtectionEnabled = () => (bool?)IConfigBase.Config.ReadConfig()["enableSsrfProtection"] ?? true;

// 内置 Daemon 由 Desktop 管理监听策略，默认仅本机访问，也可显式开启外部访问。
bool isEmbeddedDaemon = string.Equals(
    Environment.GetEnvironmentVariable("MaioKc_EMBEDDED_DAEMON"),
    "true",
    StringComparison.OrdinalIgnoreCase);

// 检查启动参数
var argHost = builder.Configuration["host"]; // 支持 --host 或 /host
var argPort = builder.Configuration["port"]; // 支持 --port 或 /port
var argNoBrowser = builder.Configuration["nobrowser"]; // 支持 --nobrowser 或 /nobrowser
bool configUpdated = false;

//传入了 host 参数，更新配置
if (!isEmbeddedDaemon && !string.IsNullOrWhiteSpace(argHost))
{
    IConfigBase.Config.WriteConfigKey("listenHost", argHost);
    configUpdated = true;
}

// 传入了 port 参数，更新配置
if (!string.IsNullOrWhiteSpace(argPort))
{
    IConfigBase.Config.WriteConfigKey("listenPort", argPort);
    configUpdated = true;
}

if (!string.IsNullOrWhiteSpace(argNoBrowser))
{
    if (argNoBrowser == "true")
    {
        IConfigBase.Config.WriteConfigKey("openWebConsoleOnLaunch", !bool.Parse(argNoBrowser));
        configUpdated = true;
    }
}

// 子节点相关的参数 --slave / --linkkey
var argSlave = builder.Configuration["slave"];
var argLinkKey = builder.Configuration["linkkey"];

bool hasSlaveSwitch = args.Any(a => a.Equals("--slave", StringComparison.OrdinalIgnoreCase) || a.Equals("/slave", StringComparison.OrdinalIgnoreCase));

bool? forcedSlaveMode = null;
if (hasSlaveSwitch || !string.IsNullOrWhiteSpace(argSlave))
{
    forcedSlaveMode = !bool.TryParse(argSlave, out var parsedMode) || parsedMode;
    configUpdated = true;
}
if (!string.IsNullOrWhiteSpace(argLinkKey)) configUpdated = true;
bool modeBlocked = NodeModeService.ConfigureStartup(forcedSlaveMode, argLinkKey);

if (configUpdated || modeBlocked)
{
    var loggerTemp = LoggerFactory.Create(l => l.AddConsole()).CreateLogger("Bootstrap");
    if (modeBlocked) loggerTemp.LogWarning("已有已配对的子节点，启动参数切换被拒绝，继续使用主节点模式");
    loggerTemp.LogInformation("启动配置已更新，当前子节点模式: {IsSlaveMode}", NodeModeService.IsSlaveMode);
}

// 读取最终配置
var finalConfig = IConfigBase.Config.ReadConfig();
string finalIp = isEmbeddedDaemon
    ? "localhost"
    : finalConfig["listenHost"]?.ToString() ?? "";
string finalPort = finalConfig["listenPort"]?.ToString() ?? "";
bool allowExternalAccess = false;
if (isEmbeddedDaemon)
{
    bool.TryParse(finalConfig["allowExternalAccess"]?.ToString(), out allowExternalAccess);
}

// 默认值回退
string targetIp = string.IsNullOrEmpty(finalIp) ? "localhost" : finalIp;
string targetPort = string.IsNullOrWhiteSpace(finalPort) ? "3888" : finalPort;
int port = int.Parse(targetPort);

// 检测SSL开启状态
bool enableSsl = (bool?)IConfigBase.Config.ReadConfig()["enableSsl"] ?? false;
string protocol = enableSsl ? "https" : "http";
string listenAddr = isEmbeddedDaemon && allowExternalAccess
    ? $"{protocol}://0.0.0.0:{targetPort} 和 {protocol}://[::]:{targetPort}"
    : $"{protocol}://{targetIp}:{targetPort}";

builder.WebHost.ConfigureKestrel(serverOptions =>
{
    Action<Microsoft.AspNetCore.Server.Kestrel.Core.ListenOptions> configureListen = listenOptions =>
    {
        if (enableSsl)
        {
            SslCertificateManager.ReloadCertificate();

            listenOptions.UseHttps(httpsOptions =>
            {
                httpsOptions.ServerCertificateSelector = (context, domain) =>
                {
                    return SslCertificateManager.GetCertificate(); 
                };
            });
        }
    };
    
    if (isEmbeddedDaemon && allowExternalAccess)
    {
        // Kestrel 的 ListenAnyIP 使用 IPv6Any，并在支持的平台上启用双栈，
        // 对应监听 IPv4 的 0.0.0.0 和 IPv6 的 [::]。
        serverOptions.ListenAnyIP(port, configureListen);
    }
    else if (targetIp == "0.0.0.0" || targetIp == "*")
    {
        serverOptions.ListenAnyIP(port, configureListen);
    }
    else if (targetIp.ToLower() == "localhost")
    {
        serverOptions.ListenLocalhost(port, configureListen);
    }
    else
    {
        serverOptions.Listen(System.Net.IPAddress.Parse(targetIp), port, configureListen);
    }
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSingleton<MaioKc.Daemon.Services.ResourceServices.ModDictionaryService>();

// 跨域请求配置
builder.Services.AddCors(options =>
{
    options.AddPolicy(name: "AllowAll",
        policy  =>
        {
            policy.AllowAnyOrigin()
                .AllowAnyHeader()
                .AllowAnyMethod();
        });
});

builder.Services.AddSingleton<NodeAuthorization>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSignalR(options => options.AddFilter<NodeAuthorizationHubFilter>());

// 权限拦截处理器
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationMiddlewareResultHandler, CustomAuthorizationResultHandler>();

// 注册单例服务
builder.Services.AddSingleton(typeof(IBackgroundTaskQueue<>), typeof(BackgroundTaskQueue<>));
builder.Services.AddSingleton<InstanceStateStore>();
builder.Services.AddSingleton<InstanceConsoleService>();
builder.Services.AddSingleton<InstanceLauncherService>();
builder.Services.AddSingleton<IInstanceLifecycleService, InstanceLifecycleService>();
builder.Services.AddSingleton<IInstanceConsoleService, InstanceInputService>();
builder.Services.AddSingleton<IInstanceBackupService, InstanceBackupService>();
builder.Services.AddSingleton<InstanceBackupOperations>();


builder.Services.AddHostedService<InstanceMonitorWorker>();
builder.Services.AddSingleton<SystemMonitor>();
builder.Services.AddSingleton<CreationTaskTracker>();
builder.Services.AddSingleton<BackgroundTaskManager>();
builder.Services.AddSingleton<IBackgroundTaskManager>(sp => sp.GetRequiredService<BackgroundTaskManager>());
builder.Services.AddSingleton<ArchiveService>();
builder.Services.AddSingleton<IMaioKcEvents, MaioKcEventBus>();
builder.Services.AddKeyedTransient<Func<string, bool>>(MaioKc.SDK.SslCertificates.ReloadServiceKey,
    (_, _) => SslCertificateManager.TryReloadCertificate);
// 插件的一些服务
var pluginManager = new PluginManager();
builder.Services.AddSingleton(pluginManager);
builder.Services.AddSingleton<PluginPackageService>();
builder.Services.AddSingleton<NodeSyncService>();
builder.Services.AddSingleton<NodeIdentityStore>();
builder.Services.AddHostedService<RegistryHeartbeatService>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Mvc.Infrastructure.IActionDescriptorChangeProvider>(HotReloadActionDescriptorChangeProvider.Instance);
builder.Services.Replace(ServiceDescriptor.Transient<Microsoft.AspNetCore.Mvc.Controllers.IControllerActivator, PluginControllerActivator>());
builder.Services.Replace(ServiceDescriptor.Transient(typeof(Microsoft.AspNetCore.SignalR.IHubActivator<>), typeof(MaioKc.Daemon.Services.PluginsService.PluginHubActivator<>)));

// 后台服务注册
builder.Services.AddHostedService<ServerCreationService>();
builder.Services.AddHostedService<ServerUpdateService>();
builder.Services.AddHostedService<TempFileCleanupService>();
builder.Services.AddHostedService<TaskSchedulerService>();
builder.Services.AddHostedService<SystemMonitorWorker>();

// 瞬时服务注册
builder.Services.AddScoped<IJavaScannerService,JavaScannerService>();
builder.Services.AddScoped<IPythonScannerService,PythonScannerService>();
builder.Services.AddTransient<NeoForgeInstallerService>();
builder.Services.AddTransient<ServerDeploymentService>();

// 资源下载相关服务注册
builder.Services.AddHttpClient<IResourceProvider, CurseForgeService>(c => c.Timeout = TimeSpan.FromSeconds(8));
builder.Services.AddHttpClient<IResourceProvider, ModrinthService>(c => c.Timeout = TimeSpan.FromSeconds(8));
builder.Services.AddTransient<IUnifiedResourceService, UnifiedResourceService>();

// 配置真实IP回传协议
var enableCdnProxy = (bool?)IConfigBase.Config.ReadConfigKey("enableCdnProxy") ?? false;
var cdnProxyIpHeader = IConfigBase.Config.ReadConfigKey("cdnProxyIpHeader")?.ToString() ?? "X-Forwarded-For";
var cdnProxySecretValue = IConfigBase.Config.ReadConfigKey("cdnProxySecretValue")?.ToString();
var cdnProxySecretHeader = "X-MaioKc-CDN-Secret-Key"; // 固定请求头

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    if (enableCdnProxy)
    {
        options.ForwardedForHeaderName = cdnProxyIpHeader;
        // Restore the public origin before WebAuthn validation, under the existing proxy opt-in/secret checks.
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
        options.KnownIPNetworks.Clear(); 
        options.KnownProxies.Clear();
    }
});

// 错误中间件
var mvcBuilder = builder.Services.AddControllers()
    .AddNewtonsoftJson()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var firstErrorMessage = context.ModelState.Values
                .SelectMany(v => v.Errors)
                .FirstOrDefault()?.ErrorMessage ?? "请求参数验证失败";
            var response = new ApiResponse<object>
            {
                Code = 400,
                Message = firstErrorMessage
            };
            return new BadRequestObjectResult(response);
        };
    });

// 插件删除 & 更新（旧版逻辑 暂时保留 大概率用不上的了）

var pluginsPath = Path.Combine(IConfigBase.GetAppDataPath(), "Plugins");
var pluginLogger = bootstrapLoggerFactory.CreateLogger("PluginLoader");

if (!Directory.Exists(pluginsPath))
{
    Directory.CreateDirectory(pluginsPath);
}
else
{
    // 处理删除插件
    foreach (var deleteFile in Directory.GetFiles(pluginsPath, "*.dll.delete"))
    {
        var targetDll = deleteFile.Substring(0, deleteFile.Length - 7); 
        try
        {
            if (File.Exists(targetDll)) 
            {
                File.Delete(targetDll);
            }
            File.Delete(deleteFile);
            pluginLogger.LogInformation($"[MaioKc Plugin] 已清理待删除插件文件: {Path.GetFileName(targetDll)}");
        }
        catch (Exception ex)
        {
            pluginLogger.LogWarning($"[MaioKc Plugin] 无法删除插件文件 {Path.GetFileName(targetDll)}: {ex.Message}");
        }
    }

    // 处理插件更新
    foreach (var newFile in Directory.GetFiles(pluginsPath, "*.dll.new"))
    {
        var targetDll = newFile.Substring(0, newFile.Length - 4);
        try
        {
            if (File.Exists(targetDll)) 
            {
                File.Delete(targetDll);
            }
            File.Move(newFile, targetDll);
            pluginLogger.LogInformation($"[MaioKc Plugin] 已应用插件更新/安装: {Path.GetFileName(targetDll)}");
        }
        catch (Exception ex)
        {
            pluginLogger.LogWarning($"[MaioKc Plugin] 无法应用插件更新 {Path.GetFileName(targetDll)}: {ex.Message}");
        }
    }
}

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<MaioKc.Daemon.Services.UploadSessionService>();
builder.Services.AddSingleton<MaioKc.Daemon.Services.Migration.MigrationService>();
builder.Services.AddDataProtection()
    .SetApplicationName("MaioKc")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(IConfigBase.GetAppDataPath(), "DataProtection-Keys")));
builder.Services.AddSingleton<AccountSecurityService>();

var app = builder.Build();

// 重新初始化日志
var loggerFactory = app.Services.GetRequiredService<ILoggerFactory>();
var logger = loggerFactory.CreateLogger("Program");

// 初始化 PluginManager 服务
var partManager = app.Services.GetRequiredService<Microsoft.AspNetCore.Mvc.ApplicationParts.ApplicationPartManager>();
pluginManager.Initialize(app.Services, partManager, loggerFactory.CreateLogger<PluginManager>(), builder.Services, app);

// 注册全局动态高级路由源
var dataSources = ((Microsoft.AspNetCore.Routing.IEndpointRouteBuilder)app).DataSources;
dataSources.Add(pluginManager.DynamicEndpoints);


// 注册代理方法给SDK
MaioKc.SDK.MaioKc.Initialize(
    new DaemonConfigProvider(),
    new DaemonLoggerProvider(loggerFactory),
    new DaemonDownloadProvider(),
    new DaemonHttpProvider(),
    app.Services.GetRequiredService<IBackgroundTaskManager>(),
    app.Services.GetRequiredService<IMaioKcEvents>()
);

IConfigBase.Initialize(loggerFactory);

logger.LogInformation("\n  __  __   ____    _      __  __\n |  \\/  | / ___|  | |     \\ \\/ /\n | |\\/| | \\___ \\  | |      \\  / \n | |  | |  ___) | | |___   /  \\ \n |_|  |_| |____/  |_____| /_/\\_\\\n                                ");
logger.LogInformation($"MaioKc.Daemon 守护进程正在启动... 监听地址: {listenAddr}");
logger.LogInformation($"将使用 {IConfigBase.GetAppDataPath()} 作为应用程序数据目录。");
logger.LogInformation("欢迎使用MaioKc！");

IConfigBase.ServerList = new ServerListConfig();
IConfigBase.TaskList = new TaskListConfig();
IConfigBase.UserList = new UserListConfig();
IConfigBase.NodeList = new NodeListConfig();
IConfigBase.MasterNodes = new MasterNodesConfig();

bool isSlaveStartup = bool.Parse(IConfigBase.Config.ReadConfigKey("IsSlaveMode")?.ToString() ?? "false");
if (isSlaveStartup)
{
    logger.LogInformation("当前运行模式: 子节点模式");
}
else
{
    logger.LogInformation("当前运行模式: 主控模式");
}

// 插件初始化方法
if (Directory.Exists(pluginsPath))
{
    foreach (var dllPath in Directory.GetFiles(pluginsPath, "*.dll"))
    {
        pluginManager.LoadPlugin(dllPath);
    }
}

// 注入 CDN 密钥验证中间件
if (enableCdnProxy && !string.IsNullOrEmpty(cdnProxySecretValue))
{
    app.Use(async (context, next) =>
    {
        if (!context.Request.Headers.TryGetValue(cdnProxySecretHeader, out var extractedSecret) || 
            extractedSecret != cdnProxySecretValue)
        {
            // 密钥不匹配或不存在，移除对应的头信息防止IP伪造
            context.Request.Headers.Remove(cdnProxyIpHeader);
            context.Request.Headers.Remove("X-Forwarded-For");
            context.Request.Headers.Remove("X-Forwarded-Proto");
            context.Request.Headers.Remove("X-Forwarded-Host");
        }
        await next();
    });
}

app.UseForwardedHeaders();
app.UseCors("AllowAll");

var embeddedProvider = new ManifestEmbeddedFileProvider(
    Assembly.GetEntryAssembly()!, 
    "wwwroot" 
);
app.UseDefaultFiles(new DefaultFilesOptions
{
    FileProvider = embeddedProvider,
    RequestPath = ""
});

Action<StaticFileResponseContext> setCacheControl = ctx =>
{
    var fileName = ctx.File?.Name ?? "";
    var ext = Path.GetExtension(fileName).ToLowerInvariant();
    var contentType = ctx.Context.Response.ContentType ?? "";

    // 入口 HTML 必须每次回源校验：发版后旧 HTML 会引用已删除的哈希资源，一旦被 CDN/浏览器长缓存就是长时间白屏
    if (ext == ".html" || ext == ".htm" || contentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate, max-age=0";
        ctx.Context.Response.Headers.Pragma = "no-cache";
        ctx.Context.Response.Headers.Expires = "0";
        return;
    }

    switch (ext)
    {
        case ".js":
        case ".css":
        case ".png":
        case ".jpg":
        case ".jpeg":
        case ".gif":
        case ".ico":
        case ".svg":
        case ".woff":
        case ".woff2":
        case ".ttf":
        case ".eot":
        case ".webp":
        case ".avif":
        case ".mp4":
        case ".webm":
            ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            break;

        default:
            ctx.Context.Response.Headers.CacheControl = "public, max-age=300";
            break;
    }
};

app.UseResponseCompression();

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = embeddedProvider,
    RequestPath = "",
    OnPrepareResponse = setCacheControl
});

// 动态加载插件静态资源
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new MaioKc.Daemon.Services.PluginsService.PluginDynamicFileProvider(pluginManager),
    RequestPath = "/plugins",
    OnPrepareResponse = setCacheControl
});

app.UseRouting();

// 自定义的中间件
app.UseMiddleware<BlockLoopbackMiddleware>(); 
app.UseMiddleware<AuthMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthorization();

// 注册SignalR实时通讯
app.MapHub<CreationProgressHub>("/api/hubs/creationProgressHub");
app.MapHub<UpdateProgressHub>("/api/hubs/updateProgressHub");
app.MapHub<InstanceConsoleHub>("/api/hubs/instanceControlHub");
app.MapHub<SystemMonitorHub>("/api/hubs/system");
app.MapHub<DaemonUpdateHub>("/api/hubs/daemonUpdate");
app.MapControllers();


// 带扩展名的静态资源请求如果文件不存在，直接 404；
// 否则会被 SPA 回退成 index.html（200 text/html），一旦被 CDN/浏览器按资源缓存，
// 字体、图片就会长时间“看起来丢了”。
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;
    var ext = Path.GetExtension(path);
    if (!string.IsNullOrEmpty(ext))
    {
        var file = embeddedProvider.GetFileInfo(context.Request.Path);
        if (!file.Exists)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.Headers.CacheControl = "no-store";
            return;
        }
    }
    await next();
});

// SPA
app.MapFallbackToFile("index.html", new StaticFileOptions
{
    FileProvider = embeddedProvider,
    OnPrepareResponse = setCacheControl
});

var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
// 启动事件
lifetime.ApplicationStarted.Register(() =>
{
    logger.LogInformation("MaioKc 守护进程服务已就绪！欢迎使用~");
    var pluginManager = app.Services.GetRequiredService<PluginManager>();

    if (pluginManager.Plugins.Count > 0)
    {
        logger.LogInformation($"[MaioKc Plugin] 插件已就绪，共 {pluginManager.Plugins.Count} 个插件正在运行。");
    }
});
// 关闭事件
lifetime.ApplicationStopping.Register(() =>
{
    logger.LogInformation("MaioKc 守护进程正在停止，正在释放插件资源...");

    var pluginManager = app.Services.GetRequiredService<PluginManager>();

    foreach (var plugin in pluginManager.Plugins)
    {
        try
        {
            plugin.Metadata.OnUnload();
            logger.LogInformation($"[MaioKc Plugin] 插件已卸载: {plugin.Metadata.Name}");
        }
        catch (Exception ex)
        {
            logger.LogError($"[MaioKc Plugin] 插件 {plugin.Metadata.Name} 卸载时发生异常: {ex.Message}");
        }
    }
});

// 显示实例化服务
app.Services.GetService<IInstanceLifecycleService>();

// 自有部署：不再向上游注册设备、不获取上游账号 UID；本地直接启动，下载域保持默认。
logger.LogInformation("自有部署模式：跳过上游设备注册，按本地配置运行。");


app.Lifetime.ApplicationStarted.Register(() =>
{
    IConfigBase.UserList.OpenWebBrowser();
});

try
{
    app.Run();
}
finally
{
    Log.CloseAndFlush();
}
