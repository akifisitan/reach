using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.Example.Features.Echo;

internal sealed class EchoSubmissionFailureHandler
    : IRemoteCommandSubmissionFailureHandler<EchoCommand>
{
    private readonly IResultStore<EchoCommandResult> _resultStore;

    public EchoSubmissionFailureHandler(IResultStore<EchoCommandResult> resultStore)
    {
        _resultStore = resultStore;
    }

    public async Task Handle(
        EchoCommand command,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        await _resultStore.TrySetAsFailed(command.Id, exception.Message, cancellationToken);
    }
}
