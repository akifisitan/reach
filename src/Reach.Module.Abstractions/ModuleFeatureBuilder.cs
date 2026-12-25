using System.Diagnostics.CodeAnalysis;
using Reach.Relay;

namespace Reach.Module;

/// <summary>
/// Registers everything that makes up a single feature (CLI command, JSON serialization
/// metadata, handlers) in one place. See <see cref="ModuleBuilder.AddFeature" />.
/// </summary>
public sealed class ModuleFeatureBuilder
{
    private readonly IServiceCollection _services;

    private readonly ModuleBuilder _module;
    private Action<IServiceCollection>? _wireServices;
    private bool _usesWire;

    internal ModuleFeatureBuilder(ModuleBuilder module, IServiceCollection services)
    {
        _module = module;
        _services = services;
    }

    /// <summary>
    /// Registers the feature's root CLI command so the application root command picks it up.
    /// </summary>
    public ModuleFeatureBuilder WithRootCliCommand<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCliCommand
    >()
        where TCliCommand : class, IRootCliCommand
    {
        _module.AddRootCliCommand<TCliCommand>();

        return this;
    }

    /// <summary>
    /// Registers a feature CLI command that is attached to a parent command.
    /// </summary>
    public ModuleFeatureBuilder WithChildCliCommand<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCliCommand
    >()
        where TCliCommand : class, IChildCliCommand
    {
        _module.OnLocalCli(services => services.AddSingleton<TCliCommand>());

        return this;
    }

    /// <summary>
    /// Registers a <see cref="CliCommandHandler{TPayload, TResult}" /> (an
    /// <see cref="IHandler{TBasePayload, TBaseResult}" /> of <see cref="CliCommandPayload" />/
    /// <see cref="CliCommandResult" />).
    /// </summary>
    public ModuleFeatureBuilder WithCliCommandHandler<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler
    >()
        where THandler : class, IHandlerMetadata, IHandler<CliCommandPayload, CliCommandResult> =>
        WithHandler<THandler, CliCommandPayload, CliCommandResult>(ModuleHost.LocalCli);

    /// <summary>
    /// Registers an <see cref="RpcHandler{TPayload, TResult}" /> (an
    /// <see cref="IHandler{TBasePayload, TBaseResult}" /> of <see cref="RpcPayload" />/
    /// <see cref="RpcResult" />).
    /// </summary>
    public ModuleFeatureBuilder WithRpcHandler<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler
    >(string name)
        where THandler : class,
            IHandlerMetadata,
            IHandler<RpcPayload, RpcResult>,
            IRpcWireRegistration
    {
        RegisterWireTypes(registry => THandler.Register(registry, name));
        return WithHandler<THandler, RpcPayload, RpcResult>(ModuleHost.LocalServer);
    }

    public ModuleFeatureBuilder WithCommandStatusHandler<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler
    >(string name)
        where THandler : class,
            IHandlerMetadata,
            IHandler<RpcPayload, RpcResult>,
            ICommandStatusRegistration => WithRpcHandler<THandler>(name);

    public ModuleFeatureBuilder WithRpcResultCase<TResult, TCase>(string suffix)
        where TResult : RpcResult
        where TCase : TResult
    {
        RegisterWireTypes(registry => registry.RegisterRpcResultCase<TResult, TCase>(suffix));
        return this;
    }

    internal ModuleFeatureBuilder AddWireService<T>(T service)
        where T : class
    {
        _wireServices += services => services.AddSingleton(service);
        return this;
    }

    // WithJson may precede the handler that determines which hosts need this feature.
    internal void RegisterWireServices()
    {
        if (_usesWire)
        {
            _wireServices?.Invoke(_services);
        }
    }

    private void RegisterWireTypes(WireRegistration registration, bool relay = false)
    {
        if (relay ? !_module.Host.UsesRelay() : !_module.Host.UsesRpc())
        {
            return;
        }
        _usesWire = true;
        _services.AddSingleton(registration);
    }

    /// <summary>
    /// Registers a <see cref="RelayCommandHandler{TPayload, TResult}" /> (an
    /// <see cref="IHandler{TBasePayload, TBaseResult}" /> of <see cref="RelayCommand" />/
    /// <see cref="RelayCommandResult" />).
    /// </summary>
    public ModuleFeatureBuilder WithRelayCommandHandler<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler
    >()
        where THandler : class,
            IHandlerMetadata,
            IHandler<RelayCommand, RelayCommandResult>,
            IRelayWireRegistration
    {
        RegisterWireTypes(THandler.Register, relay: true);
        return WithHandler<THandler, RelayCommand, RelayCommandResult>(ModuleHost.RemoteAgent);
    }

    /// <summary>
    /// Registers a <see cref="RelayCommandResultHandler{TPayload}" /> (an
    /// <see cref="IHandler{TBasePayload, TBaseResult}" /> of <see cref="RelayCommandResult" />/
    /// <see cref="Unit" />).
    /// </summary>
    public ModuleFeatureBuilder WithRelayCommandResultHandler<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler
    >()
        where THandler : class, IHandlerMetadata, IHandler<RelayCommandResult, Unit> =>
        WithHandler<THandler, RelayCommandResult, Unit>(ModuleHost.LocalServer);

    public ModuleFeatureBuilder WithRemoteCommandRpcHandler<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler
    >(string name)
        where THandler : class,
            IHandlerMetadata,
            IHandler<RpcPayload, RpcResult>,
            IRemoteCommandRpcHandler,
            IRpcWireRegistration
    {
        RegisterWireTypes(registry => THandler.Register(registry, name));
        _services.AddSingleton(HandlerDescriptor.Create<THandler, RpcPayload, RpcResult>());
        if (_module.Host != ModuleHost.LocalServer)
        {
            return this;
        }
        _services.AddSingleton<THandler>();
        _services.AddSingleton<IHandler<RpcPayload, RpcResult>>(serviceProvider =>
            serviceProvider.GetRequiredService<THandler>()
        );
        _services.AddSingleton<IRemoteCommandRpcHandler>(serviceProvider =>
            serviceProvider.GetRequiredService<THandler>()
        );

        return this;
    }

    /// <summary>
    /// Registers a handler for the given base payload/result pair
    /// (e.g. <see cref="RpcPayload" />/<see cref="RpcResult" />).
    /// </summary>
    private ModuleFeatureBuilder WithHandler<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler,
        TBasePayload,
        TBaseResult
    >(ModuleHost host)
        where THandler : class, IHandlerMetadata, IHandler<TBasePayload, TBaseResult>
    {
        if (_module.Host == host)
        {
            _services.AddSingleton<IHandler<TBasePayload, TBaseResult>, THandler>();
        }
        _services.AddSingleton(HandlerDescriptor.Create<THandler, TBasePayload, TBaseResult>());

        return this;
    }
}
