using System.Diagnostics;
using System.Text.Json;
using Reach.Cli;
using Reach.Cli.Console;
using Reach.Infra.DurableQueue;
using Reach.Infra.OptionsValidation;
using Reach.Infra.Persistence;
using Reach.Module;
using Reach.Module.Example.Bookmarks;
using Reach.Module.Example.Echo;
using Reach.Module.Example.LogSearch;
using Reach.Module.Example.RemoteClock;
using Reach.Module.Example.SystemInfo;
using Reach.Module.Example.TextTools;
using Reach.Module.SoapSearch;
using Reach.Relay;
using Reach.Relay.Confluence;
using ZLogger.Formatters;

namespace Reach.Hosting;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddHosting(
        this IServiceCollection services,
        IConfiguration configuration,
        string basePath,
        ModuleHost host
    )
    {
        services
            .AddOptions<WorkerPollingOptions>()
            .Bind(configuration.GetSection(nameof(WorkerPollingOptions)))
            .WithValidator<WorkerPollingOptions, WorkerPollingOptionsValidator>();
        services.AddSingleton<IConsolePrompter, ConsolePrompter>();
        services.AddSingleton<IConsoleWriter, ConsoleWriter>();
        services.AddSingleton(TimeProvider.System);

        services.AddWireJson();
        services.AddSingleton(sp => new JsonPayloadSerializer(
            sp.GetRequiredService<JsonSerializerOptions>()
        ));
        services.AddSingleton<IRelayPayloadSerializer>(sp =>
            sp.GetRequiredService<JsonPayloadSerializer>()
        );
        services.AddSingleton<IPersistencePayloadSerializer>(sp =>
            sp.GetRequiredService<JsonPayloadSerializer>()
        );
        services.AddSingleton<IRpcPayloadSerializer>(sp =>
            sp.GetRequiredService<JsonPayloadSerializer>()
        );
        services.AddSingleton<ISingleAppInstanceLock, SingleAppInstanceLock>();

        services.AddSingleton<IDurableQueueDataSerializer>(sp =>
            sp.GetRequiredService<JsonPayloadSerializer>()
        );

        var sharedDataPath = ReachAppPaths.SharedPath;
        services.AddConfluenceRelay(sharedDataPath);

        services.AddPersistence();

        services.AddSingleton(new ModuleEnvironment(basePath, sharedDataPath, host));
        services.AddReachModules(host);
        return services;
    }

    public static IServiceCollection AddReachModules(
        this IServiceCollection services,
        ModuleHost host
    ) => services.AddModules(host, module =>
        {
            module.AddExampleBookmarksModule();
            module.AddExampleLogSearchModule();
            module.AddExampleEchoModule();
            module.AddExampleRemoteClockModule();
            module.AddExampleSystemInfoModule();
            module.AddExampleTextToolsModule();
            module.AddSoapSearchModule();
        });

    public static IServiceCollection AddReachLogging(
        this IServiceCollection services,
        IConfiguration configuration,
        ReachAppPaths paths
    )
    {
        services.AddLogging(x =>
        {
            x.ClearProviders()
                .AddConfiguration(configuration.GetSection("Logging"))
                .AddZLoggerFile(paths.LogFilePath, options =>
                {
                    options.UsePlainTextFormatter(
                        static (PlainTextZLoggerFormatter formatter) =>
                        {
                            formatter.SetPrefixFormatter(
                                $"[{0:local-longdate}][{1:short}][{2}] ",
                                (in MessageTemplate template, in LogInfo logInfo) =>
                                    template.Format(
                                        logInfo.Timestamp,
                                        logInfo.LogLevel,
                                        logInfo.Category
                                    )
                            );
                        }
                    );
                });
        });

        OpenLogFileOnStart(configuration, paths);

        return services;
    }

    private static void OpenLogFileOnStart(IConfiguration configuration, ReachAppPaths paths)
    {
        var options = configuration
            .GetSection(ReachLoggingOptions.SectionName)
            .Get<ReachLoggingOptions>();

        if (options?.OpenLogFileOnStart != true)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(paths.LogFilePath)!);

            if (!File.Exists(paths.LogFilePath))
            {
                File.WriteAllText(paths.LogFilePath, string.Empty);
            }

            using var _ = Process.Start(
                new ProcessStartInfo { FileName = paths.LogFilePath, UseShellExecute = true }
            );
        }
        catch
        {
            // Opening the log file is a debugging convenience and must not block startup.
        }
    }
}
