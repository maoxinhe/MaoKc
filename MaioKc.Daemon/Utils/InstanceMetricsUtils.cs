namespace MaioKc.Daemon.Utils;

/// <summary>
/// 实例资源指标的纯计算逻辑（CPU 百分比换算）。
/// </summary>
public static class InstanceMetricsUtils
{
    /// <summary>
    /// 由前后两次采样计算原生进程 CPU 百分比：CPU 时间增量 / 墙钟时间增量 / 核心数 × 100，
    /// 钳位到 0-100；墙钟时间增量非正时返回 0。核心数非正时按 1 处理（防御 0/0 产生 NaN）。
    /// </summary>
    public static double ComputeCpuPercent(double cpuTimePassedMs, double timePassedMs, int processorCount)
    {
        if (timePassedMs <= 0) return 0;
        if (processorCount <= 0) processorCount = 1;
        double cpuUsage = (cpuTimePassedMs / timePassedMs) / processorCount * 100;
        if (cpuUsage > 100) cpuUsage = 100;
        if (cpuUsage < 0) cpuUsage = 0;
        return cpuUsage;
    }
}
