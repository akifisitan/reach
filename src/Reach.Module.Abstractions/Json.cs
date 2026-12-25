using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Reach.Relay;

namespace Reach.Module;

public interface IWireJsonRegistration
{
    void Configure(JsonTypeInfo jsonTypeInfo);
    IJsonTypeInfoResolver Resolver { get; }
}

public static class WireJsonExtensions
{
    public static JsonSerializerOptions CreateJsonSerializerOptions(
        IReadOnlyList<IWireJsonRegistration> jsonTypeInfoRegistrations
    )
    {
        var jsonSerializerOptions = new JsonSerializerOptions
        {
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };

        jsonSerializerOptions.TypeInfoResolverChain.Add(
            ModuleJsonSerializerContext.Default.WithAddedModifier(jsonTypeInfo =>
            {
                jsonTypeInfo.RegisterDerivedType<RpcResult, RemoteCommandRequest>(
                    "remoteCommand.request"
                );
                jsonTypeInfo.RegisterResultTypes<RpcResult, RemoteCommandSubmissionResult>(
                    "remoteCommand.submission.result",
                    (
                        typeof(RemoteCommandSubmissionResult.Accepted),
                        "remoteCommand.submission.result.accepted"
                    ),
                    (
                        typeof(RemoteCommandSubmissionResult.Failed),
                        "remoteCommand.submission.result.failed"
                    )
                );

                foreach (var jsonRegistration in jsonTypeInfoRegistrations)
                {
                    jsonRegistration.Configure(jsonTypeInfo);
                }
            })
        );

        foreach (var jsonRegistration in jsonTypeInfoRegistrations)
        {
            jsonSerializerOptions.TypeInfoResolverChain.Add(
                jsonRegistration.Resolver.WithAddedModifier(jsonRegistration.Configure)
            );
        }

        return jsonSerializerOptions;
    }

    public static void RegisterRelayCommand<TCommand, TResult>(this JsonTypeInfo typeInfo)
        where TCommand : RelayCommand, IWireRecord
        where TResult : class
    {
        typeInfo.RegisterDerivedType(typeof(RelayCommand), typeof(TCommand), TCommand.Kind, "Kind");
        typeInfo.RegisterDerivedType(
            typeof(RelayCommandResult),
            typeof(RelayCommandResult<TResult>),
            TCommand.Kind + ".result",
            "Kind"
        );
        typeInfo.RegisterDerivedType<CommandOutcome<TResult>, CommandOutcome<TResult>.Success>(
            "success"
        );
        typeInfo.RegisterDerivedType<CommandOutcome<TResult>, CommandOutcome<TResult>.Error>(
            "error"
        );
    }

    /// <summary>
    /// Registers a derived type under its base type with an explicit type discriminator,
    /// carried in the "$type" property on the wire.
    /// </summary>
    public static void RegisterDerivedType<TBase, TDerived>(
        this JsonTypeInfo typeInfo,
        string typeDiscriminator
    )
        where TDerived : TBase =>
        typeInfo.RegisterDerivedType(typeof(TBase), typeof(TDerived), typeDiscriminator, "$type");

    /// <summary>
    /// Registers an abstract result type and its implementations for polymorphic serialization:
    /// the abstract type and the implementations are registered under TBase, and the
    /// implementations are registered under the abstract type as well, so (de)serialization
    /// works regardless of which of the two is used as the declared type.
    /// </summary>
    public static void RegisterResultTypes<TBase, TResult>(
        this JsonTypeInfo typeInfo,
        string resultDiscriminator,
        params (Type Type, string Discriminator)[] resultTypes
    )
        where TResult : TBase
    {
        typeInfo.RegisterDerivedType(typeof(TBase), typeof(TResult), resultDiscriminator, "$type");

        foreach (var (resultType, discriminator) in resultTypes)
        {
            typeInfo.RegisterDerivedType(typeof(TBase), resultType, discriminator, "$type");
            typeInfo.RegisterDerivedType(typeof(TResult), resultType, discriminator, "$type");
        }
    }

    private static void RegisterDerivedType(
        this JsonTypeInfo typeInfo,
        Type baseType,
        Type derivedType,
        string typeDiscriminator,
        string discriminatorPropertyName
    )
    {
        if (typeInfo.Type != baseType)
        {
            return;
        }

        typeInfo.PolymorphismOptions ??= new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = discriminatorPropertyName,
            IgnoreUnrecognizedTypeDiscriminators = false,
            UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FallBackToNearestAncestor,
        };

        typeInfo.PolymorphismOptions.DerivedTypes.Add(
            new JsonDerivedType(derivedType, typeDiscriminator)
        );
    }
}
