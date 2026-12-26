using FluentValidation;

namespace Reach.Module.Example.Echo;

public sealed class EchoOptions
{
    public int ExecutionDelayMs { get; set; } = 1500;
}

internal sealed class EchoOptionsValidator : AbstractValidator<EchoOptions>
{
    public EchoOptionsValidator()
    {
        RuleFor(x => x.ExecutionDelayMs).InclusiveBetween(0, 60_000);
    }
}
