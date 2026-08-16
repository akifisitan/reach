using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.LogSearch.Features.LogSearchStart;

internal sealed class SearchFileSubmissionFailureHandler
    : IRemoteCommandSubmissionFailureHandler<SearchFileCommand>
{
    private readonly IResultStore<SearchFileCommandResult> _resultStore;

    public SearchFileSubmissionFailureHandler(IResultStore<SearchFileCommandResult> resultStore)
    {
        _resultStore = resultStore;
    }

    public async Task Handle(
        SearchFileCommand command,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        await _resultStore.TrySetAsFailed(command.Id, exception.Message, cancellationToken);
    }
}
