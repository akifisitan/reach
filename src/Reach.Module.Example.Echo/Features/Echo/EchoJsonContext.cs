using Reach.Relay;

namespace Reach.Module.Example.Echo.Features.Echo;

[JsonSerializable(typeof(EchoPayload))]
[JsonSerializable(typeof(EchoCommand))]
[JsonSerializable(typeof(RelayCommandResult<EchoResult>))]
[JsonSerializable(typeof(CommandOutcome<EchoResult>.Success))]
[JsonSerializable(typeof(CommandOutcome<EchoResult>.Error))]
internal sealed partial class EchoJsonContext : JsonSerializerContext;
