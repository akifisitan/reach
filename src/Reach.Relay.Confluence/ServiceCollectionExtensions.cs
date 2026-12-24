using Reach.Infra.Credentials;
using Reach.Infra.Persistence;

namespace Reach.Relay.Confluence;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddConfluenceRelay(
        this IServiceCollection services,
        string basePath
    )
    {
        if (services.Any(x => x.ServiceType == typeof(IRelayRegistration)))
        {
            throw new InvalidOperationException("A relay has already been registered.");
        }

        services.AddSingleton<IRelayRegistration>(new RelayRegistration("confluence"));
        services.AddSingleton(new ConfluenceConfigurationStore(basePath));
        services.AddSingleton<ConfluenceCommentRelay>();
        services.AddSingleton<ConfluenceCursorRepository>();
        services.AddSingleton<IDbInitializable>(sp =>
            sp.GetRequiredService<ConfluenceCursorRepository>()
        );
        services.AddSingleton<ILocalRelay>(sp => sp.GetRequiredService<ConfluenceCommentRelay>());
        services.AddSingleton<IRemoteRelay>(sp => sp.GetRequiredService<ConfluenceCommentRelay>());
        services.AddSingleton<IConfluenceHttpClientFactory, ConfluenceHttpClientFactory>();
        services.AddSingleton<IRelayTextEncoding>(
            new BrotliCompressedRelayTextEncoding(new Base64RelayTextEncoding())
        );

        services.AddSingleton<ICredentialFileStore>(
            new DataProtectionCredentialFileStore(
                Path.Combine(basePath, ConfluenceRelaySetup.CredentialFileName),
                Path.Combine(basePath, ConfluenceRelaySetup.CredentialKeyDirectoryName),
                ConfluenceRelaySetup.CredentialPurpose
            )
        );
        services.AddSingleton<
            IConfluenceUserCredentialProvider,
            ConfluenceUserCredentialProvider
        >();

        services.AddSingleton<IRelaySetup, ConfluenceRelaySetup>();

        services.AddSingleton<IStartupCheck, ConfluenceStartupCheck>();

        return services;
    }
}
