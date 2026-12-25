namespace Reach.Module.Example.TextTools.Features.JsonFormat;

internal sealed class JsonFormatCliCommandHandler
    : CliCommandHandler<JsonFormatCliCommandPayload, JsonFormatCliCommandResult>
{
    private readonly ITextCommandRunner _runner;
    private readonly ITextTransformer _transformer;

    public JsonFormatCliCommandHandler(ITextCommandRunner runner, ITextTransformer transformer)
    {
        _runner = runner;
        _transformer = transformer;
    }

    protected override async Task<JsonFormatCliCommandResult> Handle(
        JsonFormatCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        var status = await _runner
            .Run(payload.Input, _transformer.FormatJson, cancellationToken)
            .ConfigureAwait(false);
        return new(status);
    }
}
