using System.Runtime.InteropServices;
using Reach.Module.Example.SystemInfo.Features.SystemInfo;

namespace Reach.Module.Example.SystemInfo;

internal sealed record ServerStartTime(DateTimeOffset StartedAtUtc);

internal interface ISystemInfoProvider
{
    SystemInfoResult GetSystemInfo();
}

internal sealed class SystemInfoProvider : ISystemInfoProvider
{
    private readonly TimeProvider _timeProvider;
    private readonly ServerStartTime _startTime;

    public SystemInfoProvider(TimeProvider timeProvider, ServerStartTime startTime)
    {
        _timeProvider = timeProvider;
        _startTime = startTime;
    }

    public SystemInfoResult GetSystemInfo()
    {
        var uptime = _timeProvider.GetUtcNow() - _startTime.StartedAtUtc;
        if (uptime < TimeSpan.Zero)
        {
            uptime = TimeSpan.Zero;
        }

        return new SystemInfoResult(
            Environment.MachineName,
            RuntimeInformation.OSDescription,
            RuntimeInformation.OSArchitecture.ToString(),
            RuntimeInformation.FrameworkDescription,
            Environment.ProcessorCount,
            uptime
        );
    }
}
