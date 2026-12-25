namespace Reach.Module.Example.TextTools.Features.Base64Encode;

internal static class Base64EncodeFeatureRegistration
{
    public static ModuleBuilder AddBase64EncodeFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<Base64EncodeCliCommand>()
                .WithCliCommandHandler<Base64EncodeCliCommandHandler>()
        );

        return module;
    }
}
