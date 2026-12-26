using Microsoft.Extensions.DependencyInjection;

namespace Reach.Module.Toolkit.ResultStore.Memory;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMemoryResultStore<TResult>(this IServiceCollection services)
        where TResult : class
    {
        services.AddSingleton<MemoryResultStore<TResult>>();
        services.AddSingleton<IResultStore<TResult>>(sp =>
            sp.GetRequiredService<MemoryResultStore<TResult>>()
        );

        services.AddSingleton<ICommandResultPersister<TResult>, CommandResultPersister<TResult>>();

        return services;
    }
}
