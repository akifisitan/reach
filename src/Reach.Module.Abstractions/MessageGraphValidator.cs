using Reach.Relay;

namespace Reach.Module;

internal interface IWireMetadataValidator
{
    void Validate(WireTypeRegistry registry);
}

public static class MessageGraphValidator
{
    public static void ValidateMessageGraph(this IServiceProvider services)
    {
        var descriptors = services.GetServices<HandlerDescriptor>().ToList();
        var registry = services.GetRequiredService<WireTypeRegistry>();
        var errors = new List<string>();

        foreach (
            var group in descriptors.GroupBy(x =>
                (x.BasePayloadType, x.BaseResultType, x.PayloadType)
            )
        )
        {
            if (group.Count() > 1)
            {
                errors.Add(
                    $"Multiple handlers registered for payload type '{group.Key.PayloadType}': {string.Join(", ", group.Select(x => x.HandlerType.Name))}."
                );
            }
        }

        foreach (var handler in descriptors)
        {
            if (handler.BasePayloadType == typeof(CliCommandPayload))
            {
                continue;
            }
            CheckRegistration(handler.BasePayloadType, handler.PayloadType, handler.HandlerType);
            if (handler.BaseResultType != typeof(Unit))
            {
                CheckRegistration(handler.BaseResultType, handler.ResultType, handler.HandlerType);
            }
        }

        void CheckRegistration(Type baseType, Type type, Type handler)
        {
            if (!registry.Types[baseType].Any(x => x.Type == type))
            {
                errors.Add($"Handler '{handler}' requires '{type}' registered under '{baseType}'.");
            }
        }

        var resultHandlers = descriptors
            .Where(x => x.BasePayloadType == typeof(RelayCommandResult))
            .Select(x => x.PayloadType)
            .ToHashSet();
        foreach (
            var group in descriptors
                .Where(x => x.BasePayloadType == typeof(RelayCommand))
                .GroupBy(x => x.ResultType)
        )
        {
            if (group.Count() > 1)
            {
                errors.Add(
                    $"Multiple commands use result type '{group.Key}': {string.Join(", ", group.Select(x => x.PayloadType.Name))}."
                );
            }

            if (!resultHandlers.Contains(group.Key))
            {
                errors.Add($"No result handler registered for '{group.Key}'.");
            }
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                $"Message graph validation failed:{Environment.NewLine} - "
                    + string.Join($"{Environment.NewLine} - ", errors)
            );
        }

        services.GetRequiredService<IWireMetadataValidator>().Validate(registry);
    }
}
