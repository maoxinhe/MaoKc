namespace MaioKc.SDK;

public static class MaioKc
{
    public static Interfaces.IMaioKcConfig Config { get; private set; } = null!;
    public static Interfaces.IMaioKcLogger Logger { get; private set; } = null!;
    public static Interfaces.IDownloadService Downloader { get; private set; } = null!;
    public static Interfaces.IMaioKcHttp Http { get; private set; } = null!;
    public static IServices.IBackgroundTaskManager Tasks { get; private set; } = null!;
    public static Interfaces.IMaioKcEvents Events { get; private set; } = null!;
    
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