using System.Collections.Frozen;
using Reach.Relay;

namespace Reach.Module;

public interface IHandler<TBasePayload, TBaseResult>
{
    Type PayloadType { get; }
    Task<TBaseResult> Handle(TBasePayload payload, CancellationToken cancellationToken);
}

public interface IHandlerResolver<TBasePayload, TBaseResult>
{
    IHandler<TBasePayload, TBaseResult> Resolve(TBasePayload payload);
}

public sealed class HandlerResolver<TBasePayload, TBaseResult>
    : IHandlerResolver<TBasePayload, TBaseResult>
{
    private readonly FrozenDictionary<Type, IHandler<TBasePayload, TBaseResult>> _handlers;

    public HandlerResolver(IEnumerable<IHandler<TBasePayload, TBaseResult>> handlers)
    {
        _handlers = handlers.ToFrozenDictionary(x => x.PayloadType);
    }

    public IHandler<TBasePayload, TBaseResult> Resolve(TBasePayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        if (!_handlers.TryGetValue(payload.GetType(), out var handler))
        {
            throw new NotSupportedException(
                $"No {nameof(IHandler<,>)} registered for payload type '{payload.GetType().FullName ?? payload.GetType().Name}'"
            );
        }

        return handler;
    }
}

public abstract class Handler<TPayload, TResult, TBasePayload, TBaseResult>
    : IHandler<TBasePayload, TBaseResult>,
        IHandlerMetadata
    where TPayload : TBasePayload
    where TBasePayload : notnull
    where TResult : TBaseResult
{
    static Type IHandlerMetadata.PayloadType => typeof(TPayload);
    static Type IHandlerMetadata.ResultType => typeof(TResult);

    public Type PayloadType => typeof(TPayload);

    public async Task<TBaseResult> Handle(
        TBasePayload payload,
        CancellationToken cancellationToken
    ) => await Handle((TPayload)payload, cancellationToken).ConfigureAwait(false);

    protected abstract Task<TResult> Handle(TPayload payload, CancellationToken cancellationToken);
}

public interface IRelayCommandHandler : IHandler<RelayCommand, RelayCommandResult>
{
    RelayCommandResult Error(RelayCommand command, string message);
}

public abstract class RelayCommandHandler<TCommand, TResult>
    : Handler<TCommand, RelayCommandResult<TResult>, RelayCommand, RelayCommandResult>,
        IRelayWireRegistration,
        IRelayCommandHandler
    where TCommand : RelayCommand, IWireRecord
    where TResult : class
{
    RelayCommandResult IRelayCommandHandler.Error(RelayCommand command, string message) =>
        new RelayCommandResult<TResult>(command.Id, Error(message));

    static void IRelayWireRegistration.Register(IWireTypeRegistry registry) =>
        registry.RegisterCommand<TCommand, TResult>();

    protected sealed override async Task<RelayCommandResult<TResult>> Handle(
        TCommand command,
        CancellationToken cancellationToken
    ) => new(command.Id, await Execute(command, cancellationToken).ConfigureAwait(false));

    protected abstract Task<CommandOutcome<TResult>> Execute(
        TCommand command,
        CancellationToken cancellationToken
    );

    protected static CommandOutcome<TResult> Success(TResult value) =>
        new CommandOutcome<TResult>.Success(value);

    protected static CommandOutcome<TResult> Error(string message) =>
        new CommandOutcome<TResult>.Error(message);
}

public abstract class RelayCommandResultHandler<TPayload>
    : Handler<TPayload, Unit, RelayCommandResult, Unit>
    where TPayload : RelayCommandResult;
