using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Reach.Infra.DurableQueue;
using Reach.Infra.Persistence;

namespace Reach.Resilience.Tests;

[NotInParallel]
internal sealed class QueueTests
{
    [Test]
    public async Task UnclaimedWorkCanStillRunAfterOneDay()
    {
        var token = TestContext.Current!.Execution.CancellationToken;
        await using var session = new DevSession();
        var path = Path.Combine(session.Root, "queue.db");
        var clock = new Clock();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton<IDurableQueueDataSerializer>(new StringSerializer());
        services.Configure<DbConnectionFactoryOptions>(o => o.DbPath = path);
        services.AddSingleton<DbConnectionFactory>();
        services.AddSingleton<DatabaseInitializer>();
        services.AddDurableQueue<string>(x => x, "work");
        await using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<DatabaseInitializer>().Initialize();
        try
        {
            var queue = provider.GetRequiredService<IDurableQueue<string>>();
            await queue.Enqueue("pending", token);
            clock.Now = clock.Now.AddDays(2);
            await Assert.That((await queue.Pick(token))?.Payload).IsEqualTo("pending");
        }
        finally
        {
            await using var connection = (SqliteConnection)
                await provider
                    .GetRequiredService<DbConnectionFactory>()
                    .CreateConnection(CancellationToken.None);
            SqliteConnection.ClearPool(connection);
        }
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class StringSerializer : IDurableQueueDataSerializer
    {
        public string Serialize<T>(T value) => (string)(object)value!;

        public T Deserialize<T>(string payload) => (T)(object)payload;
    }
}
