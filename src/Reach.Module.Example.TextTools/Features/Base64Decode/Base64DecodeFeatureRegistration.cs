namespace Reach.Module.Example.TextTools.Features.Base64Decode;

internal static class Base64DecodeFeatureRegistration
{
    public static ModuleBuilder AddBase64DecodeFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<Base64DecodeCliCommand>()
                .WithCliCommandHandler<Base64DecodeCliCommandHandler>()
        );

        return module;
    }
}
