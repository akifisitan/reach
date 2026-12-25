using Reach.Module.Example.RemoteClock.Features.Clock;
using Reach.Module.Toolkit.ResultStore.Memory;

namespace Reach.Module.Example.RemoteClock;

public static class ServiceCollectionExtensions
{
    public static ModuleBuilder AddExampleRemoteClockModule(this ModuleBuilder module)
    {
        module.OnHosts([ModuleHost.LocalCli, ModuleHost.LocalServer], services =>
            services.AddSingleton<IClockCalculator, ClockCalculator>()
        );
        module.OnLocalServer(services =>
        {
            services.AddMemoryResultStore<ClockMeasurement>();
        });

        module.AddClockFeature();
        return module;
    }
}
