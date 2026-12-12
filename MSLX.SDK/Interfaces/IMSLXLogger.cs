namespace MKC.SDK.Interfaces;

public interface IMKCLogger
{
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? ex = null);
    void Debug(string message);
}