using Microsoft.Extensions.DependencyInjection;

namespace Reach.Module.Toolkit.ResultStore.Memory;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMemoryResultStore<TResult>(
        this IServiceCollection services,
        TimeSpan? stalenessThreshold = null
    )
        where TResult : class
    {
        services.AddSingleton(sp => new MemoryResultStore<TResult>(
            stalenessThreshold ?? TimeSpan.MaxValue,
            sp.GetRequiredService<TimeProvider>()
        ));
        services.AddSingleton<IResultStore<TResult>>(sp =>
            sp.GetRequiredService<MemoryResultStore<TResult>>()
        );

        services.AddSingleton<ICommandResultPersister<TResult>, CommandResultPersister<TResult>>();

        return services;
    }
}
