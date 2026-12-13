namespace MaioKc.SDK.Models;

/// <summary>插件在宿主中注册/展示的元数据摘要，由 <see cref="IPlugin"/> 契约聚合而来。</summary>
public class PluginInfo
{
    /// <summary>插件唯一标识。</summary>
    public string Id { get; set; } = "";

    /// <summary>插件展示名称。</summary>
    public string Name { get; set; } = "";

    /// <summary>插件版本号。</summary>
    public string Version { get; set; } = "";

    /// <summary>插件作者名称。</summary>
    public string Developer { get; set; } = "";

    /// <summary>插件前端入口资源路径（由 Id 与版本号推导）。</summary>
    public string EntryPath => $"/plugins/{Id.ToLower()}/{Version.ToLower()}/maiokc-plugin-entry.js";
}
