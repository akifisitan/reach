using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Reach.Plugin.Abstractions;

public interface IJsonTypeInfoRegistration
{
    void Configure(JsonTypeInfo jsonTypeInfo);
    IJsonTypeInfoResolver Resolver { get; }
}

public static class PluginJsonExtensions
{
    public static JsonSerializerOptions CreateJsonSerializerOptions(
        IReadOnlyList<IJsonTypeInfoRegistration> jsonTypeInfoRegistrations
    )
    {
        var jsonSerializerOptions = new JsonSerializerOptions
        {
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };

        jsonSerializerOptions.TypeInfoResolverChain.Add(
            PluginJsonSerializerContext.Default.WithAddedModifier(jsonTypeInfo =>
            {
                foreach (var jsonRegistration in jsonTypeInfoRegistrations)
                {
                    jsonRegistration.Configure(jsonTypeInfo);
                }
            })
        );

        foreach (var jsonRegistration in jsonTypeInfoRegistrations)
        {
            jsonSerializerOptions.TypeInfoResolverChain.Add(jsonRegistration.Resolver);
        }

        return jsonSerializerOptions;
    }

    public static void RegisterDerivedType<TBase, TDerived>(
        this JsonTypeInfo typeInfo,
        string typeDiscriminator
    )
        where TDerived : TBase =>
        typeInfo.RegisterDerivedType(typeof(TBase), typeof(TDerived), typeDiscriminator);

    // Registers all derived types under TBase, deriving the type discriminator from the type
    // name (nested types use "DeclaringTypeName.TypeName", matching the explicit convention).
    public static void RegisterDerivedTypes<TBase>(
        this JsonTypeInfo typeInfo,
        params Type[] derivedTypes
    )
    {
        foreach (var derivedType in derivedTypes)
        {
            typeInfo.RegisterDerivedType(
                typeof(TBase),
                derivedType,
                GetTypeDiscriminator(derivedType)
            );
        }
    }

    // Registers an abstract result type and its implementations for polymorphic serialization:
    // the abstract type and the implementations are registered under TBase, and the
    // implementations are registered under the abstract type as well, so (de)serialization
    // works regardless of which of the two is used as the declared type.
    public static void RegisterResultFamily<TBase, TResult>(
        this JsonTypeInfo typeInfo,
        params Type[] resultTypes
    )
        where TResult : TBase
    {
        typeInfo.RegisterDerivedTypes<TBase>(typeof(TResult));
        typeInfo.RegisterDerivedTypes<TBase>(resultTypes);
        typeInfo.RegisterDerivedTypes<TResult>(resultTypes);
    }

    private static void RegisterDerivedType(
        this JsonTypeInfo typeInfo,
        Type baseType,
        Type derivedType,
        string typeDiscriminator
    )
    {
        if (typeInfo.Type != baseType)
        {
            return;
        }

        typeInfo.PolymorphismOptions ??= new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = "$type",
            IgnoreUnrecognizedTypeDiscriminators = false,
            UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FallBackToNearestAncestor,
        };

        typeInfo.PolymorphismOptions.DerivedTypes.Add(
            new JsonDerivedType(derivedType, typeDiscriminator)
        );
    }

    private static string GetTypeDiscriminator(Type type) =>
        type is { IsNested: true, DeclaringType: not null }
            ? $"{type.DeclaringType.Name}.{type.Name}"
            : type.Name;
}
