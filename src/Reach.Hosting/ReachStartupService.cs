using Microsoft.Extensions.Hosting;
using Reach.Infra.OptionsValidation;
using Reach.Infra.Persistence;
using Reach.Module;
using Reach.Relay;

namespace Reach.Hosting;

internal sealed class ReachStartupService : IHostedService
{
    private readonly IServiceProvider _services;

    public ReachStartupService(IServiceProvider services)
    {
        _services = services;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        ValidateRelayRegistration();
        ValidateOptions();
        _services.ValidateMessageGraph();

        foreach (var startupCheck in _services.GetServices<IStartupCheck>())
        {
            await startupCheck.Check(cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _services.GetRequiredService<DatabaseInitializer>().Initialize();
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private void ValidateRelayRegistration()
    {
        var registrations = _services.GetServices<IRelayRegistration>().ToList();

        if (registrations.Count != 1)
        {
            throw new InvalidOperationException(
                $"Expected exactly one relay registration, but found {registrations.Count}."
            );
        }
    }

    private void ValidateOptions()
    {
        var failures = _services
            .GetServices<IOptionsValidationTarget>()
            .Select(x => x.Validate())
            .OfType<OptionsValidationFailure>()
            .ToList();

        if (failures.Count > 0)
        {
            throw new AggregateOptionsValidationException(failures);
        }
    }
}
