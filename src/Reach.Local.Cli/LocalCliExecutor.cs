using Reach.Module;

namespace Reach.Local.Cli;

internal sealed class LocalCliExecutor : ICliCommandExecutor
{
    public async Task<int> Execute(CliCommandPayload payload, CancellationToken cancellationToken)
    {
        using var host = LocalCliStartup.CreateHost();
        var result = await host
            .Services.GetRequiredService<IHandlerResolver<CliCommandPayload, CliCommandResult>>()
            .Resolve(payload)
            .Handle(payload, cancellationToken)
            .ConfigureAwait(false);
        return result.StatusCode;
    }
}
