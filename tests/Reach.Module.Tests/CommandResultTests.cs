using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Reach.Infra.Persistence;
using Reach.Module.Example.Echo.Features.Echo;
using Reach.Module.Toolkit.ResultStore;
using Reach.Module.Toolkit.ResultStore.Memory;
using Reach.Module.Toolkit.ResultStore.Sqlite;
using Reach.Relay;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace Reach.Module.Tests;

internal sealed class CommandResultTests
{
    private static CancellationToken Token => TestContext.Current!.Execution.CancellationToken;

    [Test]
    public async Task EchoHandlerPersistsBothOutcomes()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddMemoryResultStore<EchoResult>();
        services.AddModules(ModuleHost.LocalServer, module =>
            module.AddFeature(feature =>
                feature.WithRelayCommandResultHandler<EchoCommandResultHandler>()
            )
        );

        await using var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<
            IHandlerDispatcher<RelayCommandResult, Unit>
        >();
        var store = provider.GetRequiredService<IResultStore<EchoResult>>();
        await store.Insert("one", Token);
        await store.Insert("two", Token);
        await dispatcher.Handle(
            new RelayCommandResult<EchoResult>(
                "one",
                new CommandOutcome<EchoResult>.Success(new("value"))
            ),
            Token
        );
        await dispatcher.Handle(
            new RelayCommandResult<EchoResult>(
                "two",
                new CommandOutcome<EchoResult>.Error("failure")
            ),
            Token
        );

        var first = await store.GetValue("one", Token);
        var second = await store.GetValue("two", Token);
        await Assert.That(first?.Result?.Reply).IsEqualTo("value");
        await Assert.That(second?.ErrorMessage).IsEqualTo("failure");
    }

    [Test]
    public async Task MemoryKeepsFirstTerminalOutcome()
    {
        await CheckTerminalWrites(
            new MemoryResultStore<string>(TimeSpan.FromHours(1), TimeProvider.System)
        );
    }

    [Test]
    public async Task SqliteKeepsFirstTerminalOutcome()
    {
        var path = Path.GetTempFileName();
        var factory = new DbConnectionFactory(
            NullLogger<DbConnectionFactory>.Instance,
            OptionsFactory.Create(new DbConnectionFactoryOptions { DbPath = path })
        );
        try
        {
            var store = new SqliteResultStore<string>(
                factory,
                NullLogger<SqliteResultStore<string>>.Instance,
                OptionsFactory.Create(
                    new SqliteResultStoreOptions<string>
                    {
                        TableName = "results",
                        StalenessThreshold = TimeSpan.FromHours(1),
                    }
                ),
                new StringSerializer(),
                TimeProvider.System
            );
            store.EnsureCreated();
            await CheckTerminalWrites(store);
        }
        finally
        {
            await using (
                var connection = (SqliteConnection)
                    await factory.CreateConnection(CancellationToken.None)
            )
            {
                SqliteConnection.ClearPool(connection);
            }
            File.Delete(path);
        }
    }

    private static async Task CheckTerminalWrites(IResultStore<string> store)
    {
        await store.Insert("one", Token);
        await store.Insert("two", Token);
        var persister = new CommandResultPersister<string>(store);
        var success = new RelayCommandResult<string>(
            "one",
            new CommandOutcome<string>.Success("original")
        );
        var failure = new RelayCommandResult<string>(
            "two",
            new CommandOutcome<string>.Error("failed")
        );
        await Assert.That(await persister.Store(success, Token)).IsTrue();
        await Assert.That(await persister.Store(failure, Token)).IsTrue();
        await Assert.That(await persister.Store(success, Token)).IsFalse();
        await Assert
            .That(await persister.Store(failure with { CommandId = "one" }, Token))
            .IsFalse();
        await Assert
            .That(await persister.Store(success with { CommandId = "two" }, Token))
            .IsFalse();
        var first = await store.GetValue("one", Token);
        var second = await store.GetValue("two", Token);
        await Assert.That(first?.Status).IsEqualTo(ResultStoreStatus.Complete);
        await Assert.That(first?.Result).IsEqualTo("original");
        await Assert.That(first?.ErrorMessage).IsNull();
        await Assert.That(second?.Status).IsEqualTo(ResultStoreStatus.Failed);
        await Assert.That(second?.Result).IsNull();
        await Assert.That(second?.ErrorMessage).IsEqualTo("failed");
    }

    private sealed class StringSerializer : IPersistencePayloadSerializer
    {
        public string Serialize<T>(T value) => (string)(object)value!;

        public T Deserialize<T>(string payload) => (T)(object)payload;
    }
}
