using Reach.Relay.Abstractions;

namespace Reach.Remote.Agent;

internal interface ICommandQueue
{
    Task QueueWork(RelayCommand value, CancellationToken cancellationToken);
    Task<RelayCommand?> Pick(CancellationToken cancellationToken);
    Task<RelayCommand?> PickForRetry(CancellationToken cancellationToken);
    Task SetAsSuccess(RelayCommand value, CancellationToken cancellationToken);
    Task SetAsFailed(RelayCommand value, CancellationToken cancellationToken);
}

internal sealed class CommandQueue : ICommandQueue
{
    private readonly IRelayPayloadSerializer _payloadSerializer;
    private readonly ICommandQueueRepository _repository;

    public CommandQueue(
        IRelayPayloadSerializer payloadSerializer,
        ICommandQueueRepository repository
    )
    {
        _payloadSerializer = payloadSerializer;
        _repository = repository;
    }

    public async Task QueueWork(RelayCommand value, CancellationToken cancellationToken)
    {
        await _repository.QueueWork(
            new(value.Id, _payloadSerializer.Serialize(value)),
            cancellationToken
        );
    }

    public async Task<RelayCommand?> Pick(CancellationToken cancellationToken)
    {
        var item = await _repository.PickWork(cancellationToken);

        return item is null ? null : _payloadSerializer.Deserialize<RelayCommand>(item.EventData);
    }

    public async Task<RelayCommand?> PickForRetry(CancellationToken cancellationToken)
    {
        var item = await _repository.PickWorkForRetry(cancellationToken);

        return item is null ? null : _payloadSerializer.Deserialize<RelayCommand>(item.EventData);
    }

    public Task SetAsSuccess(RelayCommand value, CancellationToken cancellationToken)
    {
        return _repository.UpdateWorkSuccess(value.Id, cancellationToken);
    }

    public Task SetAsFailed(RelayCommand value, CancellationToken cancellationToken)
    {
        return _repository.UpdateWorkFailed(value.Id, cancellationToken);
    }
}
