namespace Reach.Module.Example.TextTools.Features.JsonFormat;

internal static class JsonFormatFeatureRegistration
{
    public static ModuleBuilder AddJsonFormatFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithChildCliCommand<JsonFormatCliCommand>()
                .WithCliCommandHandler<JsonFormatCliCommandHandler>()
        );

        return module;
    }
}
