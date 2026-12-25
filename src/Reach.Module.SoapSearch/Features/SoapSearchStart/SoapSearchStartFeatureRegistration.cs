namespace Reach.Module.SoapSearch.Features.SoapSearchStart;

internal static class SoapSearchStartFeatureRegistration
{
    public static ModuleBuilder AddSoapSearchStartFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<SoapSearchStartCliCommand>()
                .WithCliCommandHandler<SoapSearchStartCliCommandHandler>()
                .WithJson(SoapSearchStartJsonContext.Default)
                .WithRemoteCommandRpcHandler<SoapSearchStartHandler>("soapSearch.start")
                .WithRelayCommandHandler<SoapSearchCommandHandler>()
                .WithRelayCommandResultHandler<SoapSearchCommandResultHandler>()
        );
        return module;
    }
}
