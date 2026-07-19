using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace Reach.Plugin.Abstractions;

/// <summary>
/// Registers everything that makes up a single plugin feature (CLI command, JSON serialization
/// metadata, handlers) in one place. See <see cref="Extensions.AddPluginFeature" />.
/// </summary>
public sealed class PluginFeatureBuilder
{
    private readonly IServiceCollection _services;

    internal PluginFeatureBuilder(IServiceCollection services)
    {
        _services = services;
    }

    /// <summary>
    /// Registers the feature's CLI command. If it implements <see cref="ICliCommand" /> it is
    /// also registered as one, so the root command picks it up.
    /// </summary>
    public PluginFeatureBuilder WithCliCommand<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCliCommand
    >()
        where TCliCommand : class
    {
        _services.AddSingleton<TCliCommand>();

        if (typeof(ICliCommand).IsAssignableFrom(typeof(TCliCommand)))
        {
            _services.AddSingleton<ICliCommand>(serviceProvider =>
                (ICliCommand)serviceProvider.GetRequiredService<TCliCommand>()
            );
        }

        return this;
    }

    /// <summary>
    /// Registers the feature's JSON serialization metadata (polymorphic type registrations
    /// and the source-generated serializer context for the feature's types).
    /// </summary>
    public PluginFeatureBuilder WithJson<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
            TJsonTypeInfoRegistration
    >()
        where TJsonTypeInfoRegistration : class, IJsonTypeInfoRegistration
    {
        _services.AddSingleton<IJsonTypeInfoRegistration, TJsonTypeInfoRegistration>();

        return this;
    }

    /// <summary>
    /// Registers a handler for the given base payload/result pair
    /// (e.g. <see cref="RpcPayload" />/<see cref="RpcResult" />).
    /// </summary>
    public PluginFeatureBuilder WithHandler<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler,
        TBasePayload,
        TBaseResult
    >()
        where THandler : class, IHandler<TBasePayload, TBaseResult>
    {
        _services.AddSingleton<IHandler<TBasePayload, TBaseResult>, THandler>();
        _services.AddSingleton(
            PluginHandlerDescriptor.Create<THandler, TBasePayload, TBaseResult>()
        );

        return this;
    }
}
