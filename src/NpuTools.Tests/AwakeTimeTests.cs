using NpuTools.Awake.Services;
using Xunit;

namespace NpuTools.Tests;

public sealed class AwakeTimeTests
{
    [Fact]
    public void HourMinuteParserRejectsExtraComponents()
    {
        Assert.False(AwakeTime.TryParseHourMinute("09:30:99", out _));
        Assert.True(AwakeTime.TryParseHourMinute("09:30", out _));
    }
}
