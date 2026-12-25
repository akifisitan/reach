namespace Reach.Module.Example.RemoteClock.Features.Clock;

internal static class ClockFeatureRegistration
{
    public static ModuleBuilder AddClockFeature(this ModuleBuilder module)
    {
        module.AddFeature(feature =>
            feature
                .WithRootCliCommand<ClockCliCommand>()
                .WithJson(ClockJsonContext.Default)
                .WithJson(ClockPollJsonContext.Default)
                .WithCliCommandHandler<ClockCliCommandHandler>()
                .WithRemoteCommandRpcHandler<ClockRpcHandler>("example.clock.start")
                .WithCommandStatusHandler<ClockPollHandler>("example.clock.poll")
                .WithRelayCommandHandler<ClockCommandHandler>()
                .WithRelayCommandResultHandler<ClockCommandResultHandler>()
        );

        return module;
    }
}
