namespace Reach.Infra.DurableQueue;

public interface IDurableQueue<T>
{
    Task Enqueue(T value, CancellationToken cancellationToken);
    Task<T?> Pick(CancellationToken cancellationToken);
    Task<T?> PickForRetry(CancellationToken cancellationToken);
    Task Complete(T value, CancellationToken cancellationToken);
    Task Complete(T value, string resultData, CancellationToken cancellationToken);
    Task Fail(T value, CancellationToken cancellationToken);
    Task<UnpostedResult?> PickUnposted(CancellationToken cancellationToken);
    Task MarkPosted(string id, CancellationToken cancellationToken);
}

public sealed record UnpostedResult(string Id, string ResultData);
