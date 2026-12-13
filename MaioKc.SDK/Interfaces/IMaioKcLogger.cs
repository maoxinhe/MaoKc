namespace MaioKc.SDK.Interfaces;

/// <summary>宿主日志记录器，插件通过 <see cref="MaioKc.Logger"/> 写入宿主日志。</summary>
public interface IMaioKcLogger
{
    /// <summary>记录一条普通信息日志。</summary>
    void Info(string message);

    /// <summary>记录一条警告日志（非致命但需关注的情况）。</summary>
    void Warn(string message);

    /// <summary>记录一条错误日志，可附带异常对象用于堆栈记录。</summary>
    /// <param name="message">错误说明</param>
    /// <param name="ex">可选的异常实例</param>
    void Error(string message, Exception? ex = null);

    /// <summary>记录一条调试日志，仅在调试级别开启时输出。</summary>
    void Debug(string message);
}
