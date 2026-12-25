using Microsoft.Extensions.Logging.Abstractions;
using Reach.Module.Example.RemoteClock;
using Reach.Module.Example.RemoteClock.Features.Clock;
using Reach.Module.Toolkit.ResultStore;
using Reach.Module.Toolkit.ResultStore.Memory;
using Reach.Relay;

namespace Reach.Module.Tests.RemoteClock;

internal sealed class RemoteClockTests
{
    [Test]
    public async Task CalculatorComputesNtpLatencyAndOffset()
    {
        var calculator = new ClockCalculator();
        var t1 = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        // Remote clock is +500ms ahead; 100ms outbound, 20ms remote processing, 100ms inbound.
        var t2 = t1.AddMilliseconds(600);
        var t3 = t2.AddMilliseconds(20);
        var t4 = t1.AddMilliseconds(220);

        var measurement = calculator.Calculate(t1, t2, t3, t4);

        await Assert.That(measurement.Latency).IsEqualTo(TimeSpan.FromMilliseconds(200));
        await Assert.That(measurement.EstimatedOffset).IsEqualTo(TimeSpan.FromMilliseconds(500));
    }

    [Test]
    public async Task CalculatorSelectsLowestLatencySample()
    {
        var calculator = new ClockCalculator();
        var t = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var slow = new ClockMeasurement(
            t,
            t,
            t,
            t,
            TimeSpan.FromMilliseconds(350),
            TimeSpan.FromMilliseconds(40)
        );
        var fast = new ClockMeasurement(
            t,
            t,
            t,
            t,
            TimeSpan.FromMilliseconds(80),
            TimeSpan.FromMilliseconds(12)
        );
        var medium = new ClockMeasurement(
            t,
            t,
            t,
            t,
            TimeSpan.FromMilliseconds(190),
            TimeSpan.FromMilliseconds(25)
        );

        var best = calculator.SelectLowestLatency([slow, fast, medium]);

        await Assert.That(best).IsEqualTo(fast);
    }

    [Test]
    public async Task ResultHandlerTransformsMeasurementAndIgnoresDuplicates()
    {
        var token = TestContext.Current!.Execution.CancellationToken;
        var t1 = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var t2 = t1.AddMilliseconds(150);
        var t3 = t1.AddMilliseconds(160);
        var clock = new MutableTimeProvider(t1);

        var resultStore = new MemoryResultStore<ClockMeasurement>(TimeSpan.MaxValue, clock);
        await resultStore.Insert("cmd-1", token);
        clock.UtcNow = t1.AddMilliseconds(310);

        IHandler<RelayCommandResult, Unit> handler = new ClockCommandResultHandler(
            resultStore,
            new ClockCalculator(),
            clock,
            NullLogger<ClockCommandResultHandler>.Instance
        );

        await handler.Handle(
            new RelayCommandResult<RemoteClockResult>(
                "cmd-1",
                new CommandOutcome<RemoteClockResult>.Success(new RemoteClockResult(t2, t3))
            ),
            token
        );

        // Duplicate delivery arrives later with different T4 and must be ignored.
        clock.UtcNow = t1.AddSeconds(5);
        await handler.Handle(
            new RelayCommandResult<RemoteClockResult>(
                "cmd-1",
                new CommandOutcome<RemoteClockResult>.Success(new RemoteClockResult(t2, t3))
            ),
            token
        );

        var stored = await resultStore.GetValue("cmd-1", token);
        await Assert.That(stored).IsNotNull();
        await Assert.That(stored!.Status).IsEqualTo(ResultStoreStatus.Complete);
        await Assert.That(stored.Result!.Latency).IsEqualTo(TimeSpan.FromMilliseconds(300));
        await Assert.That(stored.Result.EstimatedOffset).IsEqualTo(TimeSpan.Zero);
    }

    [Test]
    public async Task ResultHandlerMarksErrorOutcomeAsFailed()
    {
        var token = TestContext.Current!.Execution.CancellationToken;
        var t1 = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var clock = new MutableTimeProvider(t1.AddMilliseconds(50));

        var resultStore = new MemoryResultStore<ClockMeasurement>(TimeSpan.MaxValue, clock);
        await resultStore.Insert("cmd-err", token);

        IHandler<RelayCommandResult, Unit> handler = new ClockCommandResultHandler(
            resultStore,
            new ClockCalculator(),
            clock,
            NullLogger<ClockCommandResultHandler>.Instance
        );

        await handler.Handle(
            new RelayCommandResult<RemoteClockResult>(
                "cmd-err",
                new CommandOutcome<RemoteClockResult>.Error("remote failure")
            ),
            token
        );

        var stored = await resultStore.GetValue("cmd-err", token);
        await Assert.That(stored).IsNotNull();
        await Assert.That(stored!.Status).IsEqualTo(ResultStoreStatus.Failed);
        await Assert.That(stored.ErrorMessage).IsEqualTo("remote failure");
    }

    private sealed class MutableTimeProvider : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; }

        public MutableTimeProvider(DateTimeOffset utcNow)
        {
            UtcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
