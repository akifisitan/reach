using Reach.Infra.OptionsValidation;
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
                .WithValidator<EchoOptions, EchoOptionsValidator>();
        });

        module.AddEchoFeature();
        return module;
    }
}
