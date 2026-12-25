namespace Reach.Module.Example.Echo.Features.Echo;

[JsonSerializable(typeof(EchoPollPayload))]
[JsonSerializable(typeof(CommandStatus<EchoResult>))]
[JsonSerializable(typeof(CommandStatus<EchoResult>.NotFound))]
[JsonSerializable(typeof(CommandStatus<EchoResult>.Ongoing))]
[JsonSerializable(typeof(CommandStatus<EchoResult>.Success))]
[JsonSerializable(typeof(CommandStatus<EchoResult>.Error))]
[JsonSerializable(typeof(CommandStatus<EchoResult>.Expired))]
internal sealed partial class EchoPollJsonContext : JsonSerializerContext;
