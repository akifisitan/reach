namespace Reach.Module.Example.TextTools.Features.UrlDecode;

internal static class UrlDecodeFeatureRegistration
{
    public static ModuleBuilder AddUrlDecodeFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<UrlDecodeCliCommand>()
                .WithCliCommandHandler<UrlDecodeCliCommandHandler>()
        );

        return module;
    }
}
