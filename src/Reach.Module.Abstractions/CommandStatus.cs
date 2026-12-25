namespace Reach.Module;

public abstract record CommandStatus<T> : RpcResult
{
    private CommandStatus() { }

    public sealed record NotFound : CommandStatus<T>;

    public sealed record Ongoing : CommandStatus<T>;

    public sealed record Success(T Value) : CommandStatus<T>;

    public sealed record Expired : CommandStatus<T>;

    public sealed record Error(string Message) : CommandStatus<T>;
}

public abstract class CommandStatusHandler<TPayload, T>
    : RpcHandler<TPayload, CommandStatus<T>>,
        ICommandStatusRegistration
    where TPayload : RpcPayload
{
    static void IRpcWireRegistration.Register(IWireTypeRegistry registry, string name) =>
        registry.RegisterCommandStatus<TPayload, T>(name);

    protected static CommandStatus<T> NotFound() => new CommandStatus<T>.NotFound();

    protected static CommandStatus<T> Ongoing() => new CommandStatus<T>.Ongoing();

    protected static CommandStatus<T> Success(T value) => new CommandStatus<T>.Success(value);

    protected static CommandStatus<T> Expired() => new CommandStatus<T>.Expired();

    protected static CommandStatus<T> Error(string message) => new CommandStatus<T>.Error(message);
}
