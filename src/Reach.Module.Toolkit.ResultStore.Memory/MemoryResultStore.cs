using System.Collections.Concurrent;

namespace Reach.Module.Toolkit.ResultStore.Memory;

public sealed class MemoryResultStore<TResult> : IResultStore<TResult>
    where TResult : class
{
    private readonly ConcurrentDictionary<string, ResultStoreEntry<TResult>> _store = [];
    private readonly TimeProvider _timeProvider;

    public TimeSpan StalenessThreshold { get; }

    public MemoryResultStore(TimeSpan stalenessThreshold, TimeProvider timeProvider)
    {
        StalenessThreshold = stalenessThreshold;
        _timeProvider = timeProvider;
    }

    public Task Insert(string id, CancellationToken cancellationToken)
    {
        var added = _store.TryAdd(
            id,
            new ResultStoreEntry<TResult>
            {
                Status = ResultStoreStatus.Ongoing,
                CreationTime = _timeProvider.GetLocalNow(),
            }
        );

        if (!added)
        {
            throw new ResultAlreadyExistsException(id);
        }

        return Task.CompletedTask;
    }

    public Task<ResultStoreEntry<TResult>?> GetValue(
        string id,
        CancellationToken cancellationToken
    ) => Task.FromResult(_store.GetValueOrDefault(id));

    public Task<bool> TrySetAsComplete(
        string id,
        TResult result,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(result);

        return Task.FromResult(
            TryUpdate(id, entry =>
                entry with
                {
                    Status = ResultStoreStatus.Complete,
                    Result = result,
                    ErrorMessage = null,
                }
            )
        );
    }

    public Task<bool> TrySetAsFailed(
        string id,
        string error,
        CancellationToken cancellationToken
    ) =>
        Task.FromResult(
            TryUpdate(id, entry =>
                entry with
                {
                    Status = ResultStoreStatus.Failed,
                    ErrorMessage = error,
                }
            )
        );

    private bool TryUpdate(
        string key,
        Func<ResultStoreEntry<TResult>, ResultStoreEntry<TResult>> update
    )
    {
        while (true)
        {
            var existing = _store.GetValueOrDefault(key);

            if (existing is null || existing.Status != ResultStoreStatus.Ongoing)
            {
                return false;
            }

            if (_store.TryUpdate(key, update(existing), existing))
            {
                return true;
            }
        }
    }
}
