using Reach.Relay;

namespace Reach.Module;

public interface IRpcClient
{
    Task<TOut> Invoke<TIn, TOut>(TIn payload, CancellationToken cancellationToken)
        where TIn : RpcPayload
        where TOut : RpcResult;
    Task<bool> CheckConnection(CancellationToken cancellationToken);
}

public abstract record RpcPayload;

public abstract record RpcResult;

public sealed record RemoteCommandRequest(RelayCommand Command) : RpcResult
{
    public string CorrelationId => Command.Id;
}

public abstract record RemoteCommandSubmissionResult : RpcResult
{
    public sealed record Accepted(string CorrelationId) : RemoteCommandSubmissionResult;

    public sealed record Failed(string CorrelationId, RemoteCommandSubmissionError Error)
        : RemoteCommandSubmissionResult;
}

public sealed record RemoteCommandSubmissionError(string Code, string Message);

public static class RemoteCommandSubmissionErrorCodes
{
    public const string SubmissionFailed = "submission_failed";
}

public interface IRemoteCommandSubmissionFailureHandler
{
    Type CommandType { get; }

    Task Handle(RelayCommand command, Exception exception, CancellationToken cancellationToken);
}

public interface IRemoteCommandSubmissionFailureHandler<in TCommand>
    : IRemoteCommandSubmissionFailureHandler
    where TCommand : RelayCommand
{
    Type IRemoteCommandSubmissionFailureHandler.CommandType => typeof(TCommand);

    Task IRemoteCommandSubmissionFailureHandler.Handle(
        RelayCommand command,
        Exception exception,
        CancellationToken cancellationToken
    ) => Handle((TCommand)command, exception, cancellationToken);

    Task Handle(TCommand command, Exception exception, CancellationToken cancellationToken);
}
