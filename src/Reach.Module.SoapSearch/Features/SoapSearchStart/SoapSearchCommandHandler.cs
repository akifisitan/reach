using Reach.Relay;

namespace Reach.Module.SoapSearch.Features.SoapSearchStart;

internal sealed class SoapSearchCommandHandler
    : RelayCommandHandler<SoapSearchCommand, SoapSearchResult>
{
    private readonly SoapSearcher _searcher;

    public SoapSearchCommandHandler(SoapSearcher searcher)
    {
        _searcher = searcher;
    }

    protected override async Task<CommandOutcome<SoapSearchResult>> Execute(
        SoapSearchCommand command,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var result = await _searcher
                .Search(command.Request, cancellationToken)
                .ConfigureAwait(false);
            return Success(result);
        }
        catch (SoapSearchConfigurationException ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Error(ex.Message);
        }
    }
}
