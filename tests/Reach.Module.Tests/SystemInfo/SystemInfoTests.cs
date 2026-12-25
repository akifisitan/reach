using Microsoft.Extensions.Logging.Abstractions;
using Reach.Module.Example.SystemInfo;
using Reach.Module.Example.SystemInfo.Features.SystemInfo;

namespace Reach.Module.Tests.SystemInfo;

internal sealed class SystemInfoTests
{
    [Test]
    public async Task ProviderReturnsRuntimeDetailsAndComputedUptime()
    {
        var start = new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(start.AddMinutes(5).AddSeconds(30));
        var provider = new SystemInfoProvider(clock, new ServerStartTime(start));

        var info = provider.GetSystemInfo();

        await Assert.That(info.MachineName).IsNotNullOrWhiteSpace();
        await Assert.That(info.OsDescription).IsNotNullOrWhiteSpace();
        await Assert.That(info.Architecture).IsNotNullOrWhiteSpace();
        await Assert.That(info.DotNetVersion).IsNotNullOrWhiteSpace();
        await Assert.That(info.ProcessorCount).IsGreaterThanOrEqualTo(1);
        await Assert
            .That(info.ServerUptime)
            .IsEqualTo(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(30));
    }

    [Test]
    public async Task ProviderClampsNegativeUptimeToZero()
    {
        var start = new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(start.AddSeconds(-10));
        var provider = new SystemInfoProvider(clock, new ServerStartTime(start));

        var info = provider.GetSystemInfo();

        await Assert.That(info.ServerUptime).IsEqualTo(TimeSpan.Zero);
    }

    [Test]
    public async Task RpcHandlerReturnsConcreteSystemInfoResult()
    {
        var start = new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(start.AddSeconds(42));
        var provider = new SystemInfoProvider(clock, new ServerStartTime(start));
        IHandler<RpcPayload, RpcResult> handler = new SystemInfoRpcHandler(
            NullLogger<SystemInfoRpcHandler>.Instance,
            provider
        );

        var result = await handler.Handle(
            new SystemInfoPayload(),
            TestContext.Current!.Execution.CancellationToken
        );

        await Assert.That(result).IsTypeOf<SystemInfoResult>();
        var typed = (SystemInfoResult)result;
        await Assert.That(typed.ServerUptime).IsEqualTo(TimeSpan.FromSeconds(42));
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FixedTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
