namespace Reach.Module;

/// <summary>
/// Describes a registered handler. Captured at registration time so the message graph can be
/// inspected (see <see cref="MessageGraphValidator" />) without instantiating any handler.
/// </summary>
internal sealed record HandlerDescriptor(
    Type HandlerType,
    Type BasePayloadType,
    Type BaseResultType,
    Type PayloadType,
    Type ResultType
)
{
    public static HandlerDescriptor Create<THandler, TBasePayload, TBaseResult>()
        where THandler : IHandler<TBasePayload, TBaseResult>, IHandlerMetadata =>
        new(
            typeof(THandler),
            typeof(TBasePayload),
            typeof(TBaseResult),
            THandler.PayloadType,
            THandler.ResultType
        );
}

public interface IHandlerMetadata
{
    static abstract Type PayloadType { get; }
    static abstract Type ResultType { get; }
}
