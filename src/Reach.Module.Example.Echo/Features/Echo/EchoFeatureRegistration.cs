namespace Reach.Module.Example.Echo.Features.Echo;

internal static class EchoFeatureRegistration
{
    public static IServiceCollection AddEchoFeature(this IServiceCollection services)
    {
        services.AddFeature(feature =>
            feature
                .WithRootCliCommand<EchoCliCommand>()
                .WithJson(EchoJsonContext.Default)
                .WithJson(EchoPollJsonContext.Default)
                .WithCliCommandHandler<EchoCliCommandHandler>()
                .WithRemoteCommandRpcHandler<EchoRpcHandler>("example.echo.start")
                .WithCommandStatusHandler<EchoPollHandler>("example.echo.poll")
                .WithRelayCommandHandler<EchoCommandHandler>()
                .WithRelayCommandResultHandler<EchoCommandResultHandler>()
        );

        return services;
    }
}
