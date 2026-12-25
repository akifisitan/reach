using Reach.Module.Example.SystemInfo.Features.SystemInfo;

namespace Reach.Module.Example.SystemInfo;

public static class ServiceCollectionExtensions
{
    public static ModuleBuilder AddExampleSystemInfoModule(this ModuleBuilder module)
    {
        module.OnLocalServer(services =>
        {
            services.TryAddSingleton(new ServerStartTime(TimeProvider.System.GetUtcNow()));
            services.AddSingleton<ISystemInfoProvider, SystemInfoProvider>();
        });

        module.AddSystemInfoFeature();
        return module;
    }
}
