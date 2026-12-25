namespace Reach.Relay;

/// <summary>
/// A record that crosses a process boundary. <see cref="Kind" /> is the record's
/// stable, explicit wire name and is used as the type tag during (de)serialization.
/// </summary>
public interface IWireRecord
{
    static abstract string Kind { get; }
}

public abstract record RelayCommand(string Id)
{
    public string Version { get; } = "1";
    public DateTimeOffset CreatedAt { get; } = DateTimeOffset.Now;
}

public abstract record RelayCommandResult(string CommandId)
{
    public string Version { get; } = "1";
    public DateTimeOffset CreatedAt { get; } = DateTimeOffset.Now;
}

public abstract record CommandOutcome<T>
    where T : class
{
    private CommandOutcome() { }

    public sealed record Success(T Value) : CommandOutcome<T>;

    public sealed record Error(string Message) : CommandOutcome<T>;
}

public sealed record RelayCommandResult<T>(string CommandId, CommandOutcome<T> Outcome)
    : RelayCommandResult(CommandId)
    where T : class;

public interface IRelayPayloadSerializer
{
    byte[] Serialize<T>(T value);
    T Deserialize<T>(ReadOnlySpan<byte> payload);
}
