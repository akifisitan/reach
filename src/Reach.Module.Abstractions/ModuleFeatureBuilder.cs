using System.Diagnostics.CodeAnalysis;
using Reach.Relay;

namespace Reach.Module;

/// <summary>
/// Registers everything that makes up a single feature (CLI command, JSON serialization
/// metadata, handlers) in one place. See <see cref="Extensions.AddFeature" />.
/// </summary>
public sealed class ModuleFeatureBuilder
{
    private readonly IServiceCollection _services;

    internal ModuleFeatureBuilder(IServiceCollection services)
    {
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
        _services.AddRootCliCommand<TCliCommand>();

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
        _services.AddSingleton<TCliCommand>();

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
        WithHandler<THandler, CliCommandPayload, CliCommandResult>();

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
        return WithHandler<THandler, RpcPayload, RpcResult>();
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

    internal ModuleFeatureBuilder AddService<T>(T service)
        where T : class
    {
        _services.AddSingleton(service);
        return this;
    }

    private void RegisterWireTypes(WireRegistration registration) =>
        _services.AddSingleton(registration);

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
        RegisterWireTypes(THandler.Register);
        return WithHandler<THandler, RelayCommand, RelayCommandResult>();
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
        WithHandler<THandler, RelayCommandResult, Unit>();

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
        _services.AddSingleton<THandler>();
        _services.AddSingleton<IHandler<RpcPayload, RpcResult>>(serviceProvider =>
            serviceProvider.GetRequiredService<THandler>()
        );
        _services.AddSingleton<IRemoteCommandRpcHandler>(serviceProvider =>
            serviceProvider.GetRequiredService<THandler>()
        );
        _services.AddSingleton(HandlerDescriptor.Create<THandler, RpcPayload, RpcResult>());

        return this;
    }

    /// <summary>
    /// Registers a handler for the given base payload/result pair
    /// (e.g. <see cref="RpcPayload" />/<see cref="RpcResult" />).
    /// </summary>
    public ModuleFeatureBuilder WithHandler<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler,
        TBasePayload,
        TBaseResult
    >()
        where THandler : class, IHandlerMetadata, IHandler<TBasePayload, TBaseResult>
    {
        _services.AddSingleton<IHandler<TBasePayload, TBaseResult>, THandler>();
        _services.AddSingleton(HandlerDescriptor.Create<THandler, TBasePayload, TBaseResult>());

        return this;
    }
}
