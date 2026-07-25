using Reach.Plugin.Abstractions;
using Reach.Plugin.Example.Features.Echo;
using Reach.Plugin.Toolkit.ResultStore;

namespace Reach.Plugin.Example;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddExamplePlugin(this IServiceCollection services)
    {
        services.AddInMemoryResultStore<EchoCommandResult>();

        services.AddSingleton<ICliCommand, ExampleCliCommand>();

        services.AddEchoFeature();

        return services;
    }
}
