namespace Reach.Relay;

public interface IRelaySetup
{
    string Name { get; }

    bool IsComplete(string appDataBasePath);

    Task<int> RunAsync(string appDataBasePath, CancellationToken cancellationToken = default);
}

public sealed class RelaySetupRequiredException : Exception
{
    public RelaySetupRequiredException(string message)
        : base(message) { }

    public RelaySetupRequiredException(string message, Exception innerException)
        : base(message, innerException) { }
}
