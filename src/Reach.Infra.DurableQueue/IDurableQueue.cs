using System.Data.Common;

namespace Reach.Infra.DurableQueue;

public sealed record QueueItem<T>(T Payload, int Attempt);

public interface IDurableQueue<T>
{
    Task Enqueue(T value, CancellationToken cancellationToken);
    Task<QueueItem<T>?> Pick(CancellationToken cancellationToken);
    Task<QueueItem<T>?> PickForRetry(CancellationToken cancellationToken);
    Task Complete(T value, CancellationToken cancellationToken);
    Task Complete(
        T value,
        DbConnection connection,
        DbTransaction transaction,
        CancellationToken cancellationToken
    );
    Task Fail(T value, CancellationToken cancellationToken);
}
