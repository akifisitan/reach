using Reach.Module.Example.RemoteClock.Features.Clock;

namespace Reach.Module.Example.RemoteClock;

internal interface IClockCalculator
{
    ClockMeasurement Calculate(
        DateTimeOffset t1LocalSendUtc,
        DateTimeOffset t2RemoteReceiveUtc,
        DateTimeOffset t3RemoteResponseUtc,
        DateTimeOffset t4LocalReceiveUtc
    );

    ClockMeasurement SelectLowestLatency(IReadOnlyList<ClockMeasurement> samples);
}

internal sealed class ClockCalculator : IClockCalculator
{
    public ClockMeasurement Calculate(
        DateTimeOffset t1LocalSendUtc,
        DateTimeOffset t2RemoteReceiveUtc,
        DateTimeOffset t3RemoteResponseUtc,
        DateTimeOffset t4LocalReceiveUtc
    )
    {
        var latency =
            (t4LocalReceiveUtc - t1LocalSendUtc) - (t3RemoteResponseUtc - t2RemoteReceiveUtc);
        var offsetTicks =
            (
                (t2RemoteReceiveUtc - t1LocalSendUtc).Ticks
                + (t3RemoteResponseUtc - t4LocalReceiveUtc).Ticks
            ) / 2;
        var offset = TimeSpan.FromTicks(offsetTicks);

        return new ClockMeasurement(
            t1LocalSendUtc,
            t2RemoteReceiveUtc,
            t3RemoteResponseUtc,
            t4LocalReceiveUtc,
            latency,
            offset
        );
    }

    public ClockMeasurement SelectLowestLatency(IReadOnlyList<ClockMeasurement> samples)
    {
        ArgumentNullException.ThrowIfNull(samples);

        if (samples.Count == 0)
        {
            throw new ArgumentException("At least one sample is required.", nameof(samples));
        }

        var best = samples[0];
        for (var i = 1; i < samples.Count; i++)
        {
            if (samples[i].Latency < best.Latency)
            {
                best = samples[i];
            }
        }

        return best;
    }
}
