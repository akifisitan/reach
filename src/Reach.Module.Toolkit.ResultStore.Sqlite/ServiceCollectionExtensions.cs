using Reach.Infra.OptionsValidation;
using Reach.Infra.Persistence;

namespace Reach.Module.Toolkit.ResultStore.Sqlite;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSqliteResultStore<TResult>(
        this IServiceCollection services,
        string tableName,
        TimeSpan stalenessThreshold
    )
        where TResult : class
    {
        services
            .AddOptions<SqliteResultStoreOptions<TResult>>()
            .Configure(options =>
            {
                options.TableName = tableName;
                options.StalenessThreshold = stalenessThreshold;
            })
            .WithValidator<
                SqliteResultStoreOptions<TResult>,
                SqliteResultStoreOptionsValidator<TResult>
            >();
        services.AddSingleton<SqliteResultStore<TResult>>();
        services.AddSingleton<IResultStore<TResult>>(sp =>
            sp.GetRequiredService<SqliteResultStore<TResult>>()
        );
        services.AddSingleton<IDbInitializable>(sp =>
            sp.GetRequiredService<SqliteResultStore<TResult>>()
        );

        services.AddSingleton<ICommandResultPersister<TResult>, CommandResultPersister<TResult>>();

        return services;
    }
}
