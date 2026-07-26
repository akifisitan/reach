using Reach.Infra.NativeConsole;
using Reach.Relay;
using Reach.Relay.Confluence;

namespace Reach.Composition;

public interface IRelaySetupCoordinator
{
    Task EnsureSetupAsync(CancellationToken cancellationToken = default);
    Task RunSetupAsync(CancellationToken cancellationToken = default);
}

public sealed class RelaySetupCoordinator : IRelaySetupCoordinator
{
    private readonly string _appDataBasePath;
    private readonly ConsoleAttacher _consoleAttacher = new();

    public RelaySetupCoordinator(string appDataBasePath)
    {
        _appDataBasePath = appDataBasePath;
    }

    public async Task EnsureSetupAsync(CancellationToken cancellationToken = default)
    {
        foreach (var setup in GetSetups())
        {
            if (!setup.IsComplete(_appDataBasePath))
            {
                await Run(setup, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public async Task RunSetupAsync(CancellationToken cancellationToken = default)
    {
        foreach (var setup in GetSetups())
        {
            await Run(setup, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task Run(IRelaySetup setup, CancellationToken cancellationToken)
    {
        _consoleAttacher.EnsureAttached();

        var exitCode = await setup
            .RunAsync(_appDataBasePath, cancellationToken)
            .ConfigureAwait(false);

        if (exitCode != 0)
        {
            throw new InvalidOperationException(
                $"Relay setup '{setup.Name}' did not complete successfully."
            );
        }
    }

    private static IReadOnlyList<IRelaySetup> GetSetups()
    {
#if RELAY_CONFLUENCE
        return [new ConfluenceRelaySetup()];
#else
        return [];
#endif
    }
}
