using System.Diagnostics.CodeAnalysis;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Reach.Options;

public sealed class FluentValidationOptions<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T
>(IValidator<T> validator) : IValidateOptions<T>
    where T : class
{
    public ValidateOptionsResult Validate(string? name, T options)
    {
        var result = validator.Validate(options);

        return result.IsValid
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                result.Errors.Select(x => $"{x.PropertyName}: {x.ErrorMessage}")
            );
    }
}

public interface IOptionsValidationTarget
{
    IEnumerable<string> Validate(IServiceProvider services);
}

public sealed class OptionsValidationTarget<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T
> : IOptionsValidationTarget
    where T : class
{
    public IEnumerable<string> Validate(IServiceProvider services)
    {
        try
        {
            _ = services.GetRequiredService<IOptions<T>>().Value;

            return [];
        }
        catch (OptionsValidationException ex)
        {
            return ex.Failures;
        }
    }
}

public static class OptionsValidationServiceCollectionExtensions
{
    public static IServiceCollection AddOptionsValidator<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
            T,
        TValidator
    >(this IServiceCollection services)
        where T : class
        where TValidator : class, IValidator<T>, new()
    {
        services.AddSingleton<IValidator<T>>(new TValidator());
        services.AddSingleton<IValidateOptions<T>, FluentValidationOptions<T>>();
        services.AddSingleton<IOptionsValidationTarget, OptionsValidationTarget<T>>();

        return services;
    }
}
