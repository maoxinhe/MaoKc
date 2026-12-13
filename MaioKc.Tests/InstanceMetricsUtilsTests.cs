using MaioKc.Daemon.Utils;

namespace MaioKc.Tests;

public class InstanceMetricsUtilsTests
{
    [Fact]
    public void Compute_NormalSample_ReturnsPercentage()
    {
        // 4 核机器，1 秒墙钟内消耗 500ms CPU → 12.5%
        Assert.Equal(12.5, InstanceMetricsUtils.ComputeCpuPercent(500, 1000, 4), 2);
    }

    [Fact]
    public void Compute_ZeroTimePassed_ReturnsZero()
    {
        Assert.Equal(0, InstanceMetricsUtils.ComputeCpuPercent(500, 0, 4));
        Assert.Equal(0, InstanceMetricsUtils.ComputeCpuPercent(500, -1, 4));
    }

    [Fact]
    public void Compute_OverCap_ClampedTo100()
    {
        Assert.Equal(100.0, InstanceMetricsUtils.ComputeCpuPercent(100000, 1000, 1));
    }

    [Fact]
    public void Compute_NegativeCpuDelta_ClampedTo0()
    {
        Assert.Equal(0.0, InstanceMetricsUtils.ComputeCpuPercent(-100, 1000, 4));
    }
}
