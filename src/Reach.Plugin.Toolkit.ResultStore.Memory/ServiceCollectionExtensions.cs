using Microsoft.Extensions.DependencyInjection;
using Reach.Plugin.Toolkit.ResultStore.Abstractions;
using Reach.Relay.Abstractions;

namespace Reach.Plugin.Toolkit.ResultStore.Memory;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMemoryResultStore<TResult>(this IServiceCollection services)
        where TResult : RelayCommandResult
    {
        services.AddSingleton<MemoryResultStore<TResult>>();
        services.AddSingleton<IResultStore<TResult>>(sp =>
            sp.GetRequiredService<MemoryResultStore<TResult>>()
        );

        return services;
    }
}
