namespace MaioKc.SDK.Interfaces;

/// <summary>POST 请求体编码方式。</summary>
public enum PluginHttpContentType { Json, FormUrlEncoded, Text, Octet }

/// <summary>统一的 HTTP 响应封装，插件据此判断成功与否、读取响应内容与响应头。</summary>
public class PluginHttpResponse
{
    /// <summary>响应正文（文本）；二进制或空响应时可能为 null。</summary>
    public string? Content { get; set; }

    /// <summary>HTTP 状态码。</summary>
    public int StatusCode { get; set; }

    /// <summary>响应头集合（键名大小写已归一）。</summary>
    public Dictionary<string, string> Headers { get; set; } = new();

    /// <summary>响应中携带的 Cookie 集合。</summary>
    public Dictionary<string, string> Cookies { get; set; } = new();

    /// <summary>是否为 2xx 成功状态码。</summary>
    public bool IsSuccessStatusCode { get; set; }

    /// <summary>请求过程中捕获的异常；无异常时为 null。</summary>
    public Exception? ResponseException { get; set; }
}

/// <summary>宿主 HTTP 客户端，插件通过 <see cref="MaioKc.Http"/> 发起对外请求。</summary>
public interface IMaioKcHttp
{
    /// <summary>发起一个 GET 请求。</summary>
    /// <param name="url">请求地址</param>
    /// <param name="queryParameters">可选的查询参数，会追加到 URL</param>
    /// <param name="headers">可选的请求头</param>
    /// <param name="timeout">可选超时时间</param>
    Task<PluginHttpResponse> GetAsync(
        string url,
        Dictionary<string, string>? queryParameters = null,
        Dictionary<string, string>? headers = null,
        TimeSpan? timeout = null);

    /// <summary>发起一个 POST 请求。</summary>
    /// <param name="url">请求地址</param>
    /// <param name="contentType">请求体编码方式</param>
    /// <param name="data">请求体对象；按 contentType 序列化</param>
    /// <param name="headers">可选的请求头</param>
    /// <param name="timeout">可选超时时间</param>
    Task<PluginHttpResponse> PostAsync(
        string url,
        PluginHttpContentType contentType,
        object data,
        Dictionary<string, string>? headers = null,
        TimeSpan? timeout = null);
}
