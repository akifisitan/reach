using Reach.Infra.OptionsValidation;

namespace Reach.Infra.Persistence;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        services.AddSingleton<DbConnectionFactory>();
        services.AddSingleton<DatabaseInitializer>();
        services
            .AddOptions<DbConnectionFactoryOptions>()
            .WithValidator<DbConnectionFactoryOptions, DbConnectionFactoryOptionsValidator>();

        return services;
    }
}
