using FluentValidation;

namespace Reach.Infra.DurableQueue;

internal sealed record DurableQueueTable(string Name);

public sealed record DurableQueueOptions
{
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(10);
    public int MaxTryCount { get; set; } = 4;
}

public sealed class DurableQueueOptionsValidator : AbstractValidator<DurableQueueOptions>
{
    public DurableQueueOptionsValidator()
    {
        RuleFor(x => x.RetryDelay).GreaterThan(TimeSpan.Zero);
        RuleFor(x => x.MaxTryCount).GreaterThan(0);
    }
}
