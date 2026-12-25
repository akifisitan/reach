using Reach.Module.Example.Echo.Features.Echo;
using Reach.Module.Toolkit.ResultStore.Memory;

namespace Reach.Module.Example.Echo;

public static class ServiceCollectionExtensions
{
    public static ModuleBuilder AddExampleEchoModule(this ModuleBuilder module)
    {
        module.OnLocalServer(services =>
        {
            services.AddMemoryResultStore<EchoResult>();
        });
        module.OnRemoteAgent(services =>
        {
            services.AddSingleton<IEchoFormatter, EchoFormatter>();
            services
                .AddOptions<EchoOptions>()
                .BindConfiguration(nameof(EchoOptions))
                .Validate(
                    x => x.ExecutionDelayMs is >= 0 and <= 60000,
                    "ExecutionDelayMs must be between 0 and 60000."
                );
        });

        module.AddEchoFeature();
        return module;
    }
}
