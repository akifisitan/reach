using Microsoft.Extensions.DependencyInjection;
using Reach.Module.Toolkit.ResultStore;

namespace Reach.Module.SoapSearch.Features.SoapSearchStart;

internal static class SoapSearchStartFeatureRegistration
{
    public static IServiceCollection AddSoapSearchStartFeature(this IServiceCollection services)
    {
        services.AddFeature(feature =>
            feature
                .WithChildCliCommand<SoapSearchStartCliCommand>()
                .WithCliCommandHandler<SoapSearchStartCliCommandHandler>()
                .WithJson<SoapSearchStartJsonRegistration>()
                .WithRemoteCommandRpcHandler<SoapSearchStartHandler>()
                .WithRelayCommandHandler<SoapSearchCommandHandler>()
                .WithStoredCommandResult<SoapSearchResult>()
        );
        return services;
    }
}
