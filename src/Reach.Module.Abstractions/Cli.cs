using System.CommandLine;

namespace Reach.Module;

public abstract class CliCommandHandler<TPayload, TResult>
    : Handler<TPayload, TResult, CliCommandPayload, CliCommandResult>
    where TPayload : CliCommandPayload
    where TResult : CliCommandResult;

public interface IRootCliCommand
{
    Command CreateCommand(ICliCommandExecutor executor);
}

public interface IChildCliCommand
{
    void AddTo(Command command, ICliCommandExecutor executor);
}

public abstract record CliCommandPayload;

public abstract record CliCommandResult(int StatusCode);

public interface ICliCommandExecutor
{
    Task<int> Execute(CliCommandPayload payload, CancellationToken cancellationToken);
}

public static class CliCommandExtensions
{
    /// <summary>
    /// Sets the command's action to build a payload from the parse result, dispatch it to its
    /// handler and return the handler result's status code.
    /// </summary>
    public static void SetPayloadAction<TPayload>(
        this Command command,
        Func<ParseResult, TPayload> payloadFactory,
        ICliCommandExecutor executor
    )
        where TPayload : CliCommandPayload
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(payloadFactory);
        ArgumentNullException.ThrowIfNull(executor);

        command.SetAction(
            (parseResult, cancellationToken) =>
                executor.Execute(payloadFactory(parseResult), cancellationToken)
        );
    }
}
