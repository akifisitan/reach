using FluentValidation;

namespace Reach.Hosting;

public sealed class WorkerPollingOptions
{
    public int IdleDelayMs { get; set; } = 1500;
    public int IdleJitterMs { get; set; } = 200;
    public int ErrorDelayMs { get; set; } = 2050;
    public int ErrorJitterMs { get; set; } = 150;
    public int RelayRecoveryDelayMs { get; set; } = 2000;
    public int RelayRecoveryJitterMs { get; set; } = 200;

    public int IdleDelay() => IdleDelayMs + Random.Shared.Next(IdleJitterMs);

    public int ErrorDelay() => ErrorDelayMs + Random.Shared.Next(ErrorJitterMs);

    public int RelayRecoveryDelay() =>
        RelayRecoveryDelayMs + Random.Shared.Next(RelayRecoveryJitterMs);
}

public sealed class WorkerPollingOptionsValidator : AbstractValidator<WorkerPollingOptions>
{
    public WorkerPollingOptionsValidator()
    {
        RuleFor(x => x.IdleDelayMs).InclusiveBetween(1, 60000);
        RuleFor(x => x.ErrorDelayMs).InclusiveBetween(1, 60000);
        RuleFor(x => x.RelayRecoveryDelayMs).InclusiveBetween(1, 60000);
        RuleFor(x => x.IdleJitterMs).InclusiveBetween(0, 60000);
        RuleFor(x => x.ErrorJitterMs).InclusiveBetween(0, 60000);
        RuleFor(x => x.RelayRecoveryJitterMs).InclusiveBetween(0, 60000);
    }
}
