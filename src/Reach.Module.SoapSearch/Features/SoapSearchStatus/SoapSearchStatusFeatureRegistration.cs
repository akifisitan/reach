namespace Reach.Module.SoapSearch.Features.SoapSearchStatus;

internal static class SoapSearchStatusFeatureRegistration
{
    public static ModuleBuilder AddSoapSearchStatusFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<SoapSearchStatusCliCommand>()
                .WithCliCommandHandler<SoapSearchStatusCliCommandHandler>()
                .WithJson(SoapSearchStatusJsonContext.Default)
                .WithCommandStatusHandler<SoapSearchStatusHandler>("soapSearch.status")
        );
        return module;
    }
}
