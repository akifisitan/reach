using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Reach.Relay;

namespace Reach.Module;

public static class WireJsonExtensions
{
    public static ModuleFeatureBuilder WithJson(
        this ModuleFeatureBuilder feature,
        JsonSerializerContext context
    ) => feature.AddService<JsonSerializerContext>(context);

    public static IServiceCollection AddWireJson(this IServiceCollection services)
    {
        services.AddSingleton<WireTypeRegistry>();
        services.AddSingleton(sp =>
            CreateOptions(
                sp.GetRequiredService<WireTypeRegistry>(),
                sp.GetServices<JsonSerializerContext>()
            )
        );
        services.AddSingleton<IWireMetadataValidator, JsonMetadataValidator>();
        return services;
    }

    private static JsonSerializerOptions CreateOptions(
        WireTypeRegistry registry,
        IEnumerable<JsonSerializerContext> contexts
    )
    {
        var resolver = JsonTypeInfoResolver.Combine([
            ModuleJsonSerializerContext.Default,
            .. contexts,
        ]);
        var options = new JsonSerializerOptions
        {
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            TypeInfoResolver = resolver.WithAddedModifier(info =>
            {
                if (!registry.Types.Contains(info.Type))
                {
                    return;
                }

                var polymorphism = new JsonPolymorphismOptions
                {
                    TypeDiscriminatorPropertyName =
                        info.Type == typeof(RelayCommand) || info.Type == typeof(RelayCommandResult)
                            ? "Kind"
                            : "$type",
                    UnknownDerivedTypeHandling =
                        JsonUnknownDerivedTypeHandling.FallBackToNearestAncestor,
                };
                foreach (var entry in registry.Types[info.Type])
                {
                    polymorphism.DerivedTypes.Add(new JsonDerivedType(entry.Type, entry.Name));
                }
                info.PolymorphismOptions = polymorphism;
            }),
        };
        options.MakeReadOnly();

        return options;
    }
}

internal sealed class JsonMetadataValidator : IWireMetadataValidator
{
    private readonly JsonSerializerOptions _options;

    public JsonMetadataValidator(JsonSerializerOptions options)
    {
        _options = options;
    }

    public void Validate(WireTypeRegistry registry)
    {
        try
        {
            foreach (var group in registry.Types)
            {
                _options.GetTypeInfo(group.Key);
            }
        }
        catch (NotSupportedException ex)
        {
            // A missing nested case can fail while resolving its enclosing type.
            // Inspect individual registrations only on failure to identify the missing case.
            foreach (var entry in registry.Types.SelectMany(group => group))
            {
                if (_options.TypeInfoResolver!.GetTypeInfo(entry.Type, _options) is null)
                {
                    throw new InvalidOperationException(
                        $"Missing generated JSON metadata for '{entry.Type}' registered as '{entry.Name}' under '{entry.BaseType}'.",
                        ex
                    );
                }
            }

            throw;
        }
    }
}
