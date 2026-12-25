namespace Reach.Module.Example.Echo.Features.Echo;

internal sealed record EchoPollPayload(string CorrelationId) : RpcPayload;
