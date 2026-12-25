using Reach.Relay;

namespace Reach.Module.Example.RemoteClock.Features.Clock;

[JsonSerializable(typeof(ClockStartPayload))]
[JsonSerializable(typeof(ClockCommand))]
[JsonSerializable(typeof(RelayCommandResult<RemoteClockResult>))]
[JsonSerializable(typeof(CommandOutcome<RemoteClockResult>.Success))]
[JsonSerializable(typeof(CommandOutcome<RemoteClockResult>.Error))]
internal sealed partial class ClockJsonContext : JsonSerializerContext;

[JsonSerializable(typeof(ClockPollPayload))]
[JsonSerializable(typeof(CommandStatus<ClockMeasurement>))]
[JsonSerializable(typeof(CommandStatus<ClockMeasurement>.NotFound))]
[JsonSerializable(typeof(CommandStatus<ClockMeasurement>.Ongoing))]
[JsonSerializable(typeof(CommandStatus<ClockMeasurement>.Success))]
[JsonSerializable(typeof(CommandStatus<ClockMeasurement>.Expired))]
[JsonSerializable(typeof(CommandStatus<ClockMeasurement>.Error))]
internal sealed partial class ClockPollJsonContext : JsonSerializerContext;
