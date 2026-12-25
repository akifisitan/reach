namespace Reach.Module.Example.TextTools.Features.Base64Decode;

internal sealed class Base64DecodeCliCommandHandler
    : CliCommandHandler<Base64DecodeCliCommandPayload, Base64DecodeCliCommandResult>
{
    private readonly ITextCommandRunner _runner;
    private readonly ITextTransformer _transformer;

    public Base64DecodeCliCommandHandler(ITextCommandRunner runner, ITextTransformer transformer)
    {
        _runner = runner;
        _transformer = transformer;
    }

    protected override async Task<Base64DecodeCliCommandResult> Handle(
        Base64DecodeCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        var status = await _runner
            .Run(payload.Input, _transformer.Base64Decode, cancellationToken)
            .ConfigureAwait(false);
        return new(status);
    }
}
