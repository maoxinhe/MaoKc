namespace MKC.SDK;

public static class MKC
{
    public static Interfaces.IMKCConfig Config { get; private set; } = null!;
    public static Interfaces.IMKCLogger Logger { get; private set; } = null!;
    public static Interfaces.IDownloadService Downloader { get; private set; } = null!;
    public static Interfaces.IMKCHttp Http { get; private set; } = null!;
    public static IServices.IBackgroundTaskManager Tasks { get; private set; } = null!;
    public static Interfaces.IMKCEvents Events { get; private set; } = null!;
    
    public static void Initialize(
        Interfaces.IMKCConfig config, 
        Interfaces.IMKCLogger logger,
        Interfaces.IDownloadService downloader,
        Interfaces.IMKCHttp http, 
        IServices.IBackgroundTaskManager tasks,
        Interfaces.IMKCEvents events)
    {
        Config ??= config;
        Logger ??= logger;
        Downloader ??= downloader;
        Http ??= http;
        Tasks ??= tasks;
        Events ??= events;
    }
}