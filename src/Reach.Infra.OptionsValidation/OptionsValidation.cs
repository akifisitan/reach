using System.Diagnostics.CodeAnalysis;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Reach.Infra.OptionsValidation;

public sealed class FluentValidationOptions<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T
>(IValidator<T> validator) : IValidateOptions<T>
    where T : class
{
    public ValidateOptionsResult Validate(string? name, T options) =>
        validator.ValidateOptions(options);
}

public static class OptionsValidatorExtensions
{
    public static ValidateOptionsResult ValidateOptions<T>(
        this IValidator<T> validator,
        T options,
        params string[] ruleSets
    )
        where T : class
    {
        var result =
            ruleSets.Length == 0
                ? validator.Validate(options)
                : validator.Validate(options, rules =>
                    rules.IncludeRulesNotInRuleSet().IncludeRuleSets(ruleSets)
                );

        return result.IsValid
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                result.Errors.Select(x => $"{x.PropertyName}: {x.ErrorMessage}")
            );
    }
}

public interface IOptionsValidationTarget
{
    OptionsValidationFailure? Validate();
}

public sealed record OptionsValidationFailure(
    Type OptionsType,
    string? OptionsName,
    IReadOnlyList<string> Failures
);

public sealed class AggregateOptionsValidationException : Exception
{
    public IReadOnlyList<OptionsValidationFailure> Failures { get; }

    public AggregateOptionsValidationException(IReadOnlyList<OptionsValidationFailure> failures)
        : base(CreateMessage(failures))
    {
        Failures = failures;
    }

    private static string CreateMessage(IReadOnlyList<OptionsValidationFailure> failures)
    {
        var messages = failures.SelectMany(failure =>
        {
            var name = string.IsNullOrEmpty(failure.OptionsName)
                ? failure.OptionsType.Name
                : $"{failure.OptionsType.Name} ({failure.OptionsName})";

            return failure.Failures.Select(message => $"{name}: {message}");
        });

        return $"Configuration validation failed:{Environment.NewLine}{string.Join(Environment.NewLine, messages)}";
    }
}

public sealed class OptionsValidationTarget<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T
>(IOptions<T> options) : IOptionsValidationTarget
    where T : class
{
    public OptionsValidationFailure? Validate()
    {
        try
        {
            _ = options.Value;

            return null;
        }
        catch (OptionsValidationException ex)
        {
            return new OptionsValidationFailure(
                ex.OptionsType,
                ex.OptionsName,
                ex.Failures.ToList()
            );
        }
    }
}

public static class OptionsValidationServiceCollectionExtensions
{
    public static OptionsBuilder<T> WithValidator<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
            T,
        TValidator
    >(this OptionsBuilder<T> builder)
        where T : class
        where TValidator : class, IValidator<T>, new()
    {
        var services = builder.Services;
        services.AddSingleton<IValidator<T>>(new TValidator());
        services.AddSingleton<IValidateOptions<T>, FluentValidationOptions<T>>();
        services.AddSingleton<IOptionsValidationTarget, OptionsValidationTarget<T>>();

        return builder;
    }
}
