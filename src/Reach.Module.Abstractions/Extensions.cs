namespace Reach.Module;

public static class Extensions
{
    public static IServiceCollection AddModules(
        this IServiceCollection services,
        ModuleHost host,
        Action<ModuleBuilder> configure
    )
    {
        services.AddSingleton(sp => new WireTypeRegistry(host, sp.GetServices<WireRegistration>()));
        services.TryAddSingleton(typeof(IHandlerDispatcher<,>), typeof(HandlerDispatcher<,>));
        configure(new ModuleBuilder(services, host));
        return services;
    }
}
