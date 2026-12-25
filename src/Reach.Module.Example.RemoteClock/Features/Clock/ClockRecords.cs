using Reach.Relay;

namespace Reach.Module.Example.RemoteClock.Features.Clock;

internal sealed record ClockCliCommandPayload(int Samples, int PollMs) : CliCommandPayload;

internal sealed record ClockCliCommandResult(int StatusCode) : CliCommandResult(StatusCode);

internal sealed record ClockStartPayload : RpcPayload;

internal sealed record ClockPollPayload(string CorrelationId) : RpcPayload;

internal sealed record ClockCommand(string Id) : RelayCommand(Id), IWireRecord
{
    public static string Kind => "exampleRemoteClock";
}

internal sealed record RemoteClockResult(
    DateTimeOffset RemoteReceiveUtc,
    DateTimeOffset RemoteResponseUtc
);

internal sealed record ClockMeasurement(
    DateTimeOffset LocalSendUtc,
    DateTimeOffset RemoteReceiveUtc,
    DateTimeOffset RemoteResponseUtc,
    DateTimeOffset LocalReceiveUtc,
    TimeSpan Latency,
    TimeSpan EstimatedOffset
);
