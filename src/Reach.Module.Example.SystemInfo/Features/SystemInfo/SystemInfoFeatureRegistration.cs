namespace Reach.Module.Example.SystemInfo.Features.SystemInfo;

internal static class SystemInfoFeatureRegistration
{
    public static ModuleBuilder AddSystemInfoFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithRootCliCommand<SystemInfoCliCommand>()
                .WithJson(SystemInfoJsonContext.Default)
                .WithCliCommandHandler<SystemInfoCliCommandHandler>()
                .WithRpcHandler<SystemInfoRpcHandler>("example.systemInfo.get")
        );

        return module;
    }
}
