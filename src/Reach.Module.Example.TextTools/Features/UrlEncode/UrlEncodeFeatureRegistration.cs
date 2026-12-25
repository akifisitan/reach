namespace Reach.Module.Example.TextTools.Features.UrlEncode;

internal static class UrlEncodeFeatureRegistration
{
    public static ModuleBuilder AddUrlEncodeFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<UrlEncodeCliCommand>()
                .WithCliCommandHandler<UrlEncodeCliCommandHandler>()
        );

        return module;
    }
}
