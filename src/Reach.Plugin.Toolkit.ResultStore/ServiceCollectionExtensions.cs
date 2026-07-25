using Microsoft.Extensions.DependencyInjection;
using Reach.Relay.Abstractions;

namespace Reach.Plugin.Toolkit.ResultStore;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInMemoryResultStore<TResult>(
        this IServiceCollection services
    )
        where TResult : RelayCommandResult
    {
        services.AddSingleton<InMemoryResultStore<TResult>>();
        services.AddSingleton<IResultStore<TResult>>(sp =>
            sp.GetRequiredService<InMemoryResultStore<TResult>>()
        );

        return services;
    }
}
