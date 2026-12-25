using System.Diagnostics.CodeAnalysis;

namespace Reach.Module;

public sealed class ModuleBuilder
{
    private readonly IServiceCollection _services;
    internal ModuleHost Host { get; }

    internal ModuleBuilder(IServiceCollection services, ModuleHost host)
    {
        _services = services;
        Host = host;
    }

    public void OnLocalCli(Action<IServiceCollection> configure)
    {
        if (Host == ModuleHost.LocalCli)
        {
            configure(_services);
        }
    }

    public void OnLocalServer(Action<IServiceCollection> configure)
    {
        if (Host == ModuleHost.LocalServer)
        {
            configure(_services);
        }
    }

    public void OnRemoteAgent(Action<IServiceCollection> configure)
    {
        if (Host == ModuleHost.RemoteAgent)
        {
            configure(_services);
        }
    }

    public void OnHosts(ReadOnlySpan<ModuleHost> hosts, Action<IServiceCollection> configure)
    {
        if (hosts.Contains(Host))
        {
            configure(_services);
        }
    }

    public ModuleBuilder AddFeature(Action<ModuleFeatureBuilder> configure)
    {
        var feature = new ModuleFeatureBuilder(this, _services);
        configure(feature);
        feature.RegisterWireServices();
        return this;
    }

    public ModuleBuilder AddRootCliCommand<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommand
    >()
        where TCommand : class, IRootCliCommand
    {
        if (Host != ModuleHost.LocalCli)
        {
            return this;
        }

        if (
            _services.Any(descriptor =>
                descriptor.ServiceType == typeof(IRootCliCommand)
                && descriptor.ImplementationType == typeof(TCommand)
            )
        )
        {
            throw new InvalidOperationException(
                $"Root CLI command '{typeof(TCommand).FullName}' is already registered."
            );
        }

        _services.AddSingleton<IRootCliCommand, TCommand>();

        return this;
    }
}
