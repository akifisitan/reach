namespace Reach.Module.Example.TextTools.Features.Base64Encode;

internal sealed class Base64EncodeCliCommandHandler
    : CliCommandHandler<Base64EncodeCliCommandPayload, Base64EncodeCliCommandResult>
{
    private readonly ITextCommandRunner _runner;
    private readonly ITextTransformer _transformer;

    public Base64EncodeCliCommandHandler(ITextCommandRunner runner, ITextTransformer transformer)
    {
        _runner = runner;
        _transformer = transformer;
    }

    protected override async Task<Base64EncodeCliCommandResult> Handle(
        Base64EncodeCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        var status = await _runner
            .Run(payload.Input, _transformer.Base64Encode, cancellationToken)
            .ConfigureAwait(false);
        return new(status);
    }
}
