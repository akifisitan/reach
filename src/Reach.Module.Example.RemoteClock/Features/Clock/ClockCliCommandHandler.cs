using System.Globalization;
using Reach.Cli;

namespace Reach.Module.Example.RemoteClock.Features.Clock;

internal sealed class ClockCliCommandHandler
    : CliCommandHandler<ClockCliCommandPayload, ClockCliCommandResult>
{
    private readonly ILogger<ClockCliCommandHandler> _logger;
    private readonly IRpcClient _rpcClient;
    private readonly IConsoleWriter _consoleWriter;
    private readonly IClockCalculator _calculator;

    public ClockCliCommandHandler(
        ILogger<ClockCliCommandHandler> logger,
        IRpcClient rpcClient,
        IConsoleWriter consoleWriter,
        IClockCalculator calculator
    )
    {
        _logger = logger;
        _rpcClient = rpcClient;
        _consoleWriter = consoleWriter;
        _calculator = calculator;
    }

    protected override async Task<ClockCliCommandResult> Handle(
        ClockCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        var measurements = new List<ClockMeasurement>(payload.Samples);

        for (var sampleIndex = 1; sampleIndex <= payload.Samples; sampleIndex++)
        {
            var measurement = await CollectSample(
                    sampleIndex,
                    payload.Samples,
                    payload.PollMs,
                    cancellationToken
                )
                .ConfigureAwait(false);

            if (measurement is null)
            {
                return new(1);
            }

            measurements.Add(measurement);
            WriteSample(sampleIndex, payload.Samples, measurement);
        }

        if (measurements.Count > 1)
        {
            var best = _calculator.SelectLowestLatency(measurements);
            _consoleWriter.WriteLine();
            _consoleWriter.WriteLine(
                $"Lowest-latency estimate ({measurements.Count.ToString(CultureInfo.InvariantCulture)} samples):"
            );
            _consoleWriter.WriteLine($"  Local UTC:        {best.LocalReceiveUtc:O}");
            _consoleWriter.WriteLine($"  Remote UTC:       {best.RemoteResponseUtc:O}");
            _consoleWriter.WriteLine($"  Latency:          {FormatMilliseconds(best.Latency)}");
            _consoleWriter.WriteLine(
                $"  Estimated Offset: {FormatSignedMilliseconds(best.EstimatedOffset)}"
            );
        }

        return new(0);
    }

    private async Task<ClockMeasurement?> CollectSample(
        int sampleIndex,
        int totalSamples,
        int pollMs,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        var sampleToken = timeout.Token;

        try
        {
            var submission = await _rpcClient
                .Invoke<ClockStartPayload, RemoteCommandSubmissionResult>(
                    new ClockStartPayload(),
                    sampleToken
                )
                .ConfigureAwait(false);

            if (submission is RemoteCommandSubmissionResult.Failed failed)
            {
                _consoleWriter.WriteLine(
                    $"Sample {sampleIndex}/{totalSamples} submission failed: {failed.Error.Message}"
                );
                return null;
            }

            if (submission is not RemoteCommandSubmissionResult.Accepted accepted)
            {
                throw new NotSupportedException(
                    $"Unexpected submission result '{submission.GetType()}'."
                );
            }

            while (true)
            {
                var pollResult = await _rpcClient
                    .Invoke<ClockPollPayload, CommandStatus<ClockMeasurement>>(
                        new ClockPollPayload(accepted.CorrelationId),
                        sampleToken
                    )
                    .ConfigureAwait(false);

                if (pollResult is CommandStatus<ClockMeasurement>.Ongoing)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(pollMs), sampleToken)
                        .ConfigureAwait(false);
                    continue;
                }

                if (pollResult is CommandStatus<ClockMeasurement>.NotFound)
                {
                    _consoleWriter.WriteLine(
                        $"Sample {sampleIndex}/{totalSamples} not found for correlation id {accepted.CorrelationId}."
                    );
                    return null;
                }

                if (pollResult is CommandStatus<ClockMeasurement>.Error pollError)
                {
                    _consoleWriter.WriteLine(
                        $"Sample {sampleIndex}/{totalSamples} failed: {pollError.Message}"
                    );
                    return null;
                }

                if (pollResult is CommandStatus<ClockMeasurement>.Expired)
                {
                    _consoleWriter.WriteLine($"Sample {sampleIndex}/{totalSamples} expired.");
                    return null;
                }

                if (pollResult is not CommandStatus<ClockMeasurement>.Success pollSuccess)
                {
                    throw new NotSupportedException(
                        $"Unexpected poll result '{pollResult.GetType()}'."
                    );
                }

                return pollSuccess.Value;
            }
        }
        catch (Exception ex)
        {
            _consoleWriter.WriteLine($"Sample {sampleIndex}/{totalSamples} failed: {ex.Message}");
            _logger.ZLogError(ex, $"Clock sample {sampleIndex} failed");
            return null;
        }
    }

    private void WriteSample(int index, int total, ClockMeasurement measurement)
    {
        if (total > 1)
        {
            _consoleWriter.WriteLine(
                $"Sample {index.ToString(CultureInfo.InvariantCulture)}/{total.ToString(CultureInfo.InvariantCulture)}:"
            );
            _consoleWriter.WriteLine($"  Local UTC:        {measurement.LocalReceiveUtc:O}");
            _consoleWriter.WriteLine($"  Remote UTC:       {measurement.RemoteResponseUtc:O}");
            _consoleWriter.WriteLine(
                $"  Latency:          {FormatMilliseconds(measurement.Latency)}"
            );
            _consoleWriter.WriteLine(
                $"  Estimated Offset: {FormatSignedMilliseconds(measurement.EstimatedOffset)}"
            );
        }
        else
        {
            _consoleWriter.WriteLine($"Local UTC:        {measurement.LocalReceiveUtc:O}");
            _consoleWriter.WriteLine($"Remote UTC:       {measurement.RemoteResponseUtc:O}");
            _consoleWriter.WriteLine(
                $"Latency:          {FormatMilliseconds(measurement.Latency)}"
            );
            _consoleWriter.WriteLine(
                $"Estimated Offset: {FormatSignedMilliseconds(measurement.EstimatedOffset)}"
            );
        }
    }

    private static string FormatMilliseconds(TimeSpan span) =>
        string.Create(CultureInfo.InvariantCulture, $"{span.TotalMilliseconds:F2} ms");

    private static string FormatSignedMilliseconds(TimeSpan span)
    {
        var sign = span >= TimeSpan.Zero ? "+" : "-";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{sign}{Math.Abs(span.TotalMilliseconds):F2} ms"
        );
    }
}
