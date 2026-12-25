using System.Globalization;
using Reach.Cli;

namespace Reach.Module.Example.SystemInfo.Features.SystemInfo;

internal sealed class SystemInfoCliCommandHandler
    : CliCommandHandler<SystemInfoCliCommandPayload, SystemInfoCliCommandResult>
{
    private readonly ILogger<SystemInfoCliCommandHandler> _logger;
    private readonly IRpcClient _rpcClient;
    private readonly IConsoleWriter _consoleWriter;

    public SystemInfoCliCommandHandler(
        ILogger<SystemInfoCliCommandHandler> logger,
        IRpcClient rpcClient,
        IConsoleWriter consoleWriter
    )
    {
        _logger = logger;
        _rpcClient = rpcClient;
        _consoleWriter = consoleWriter;
    }

    protected override async Task<SystemInfoCliCommandResult> Handle(
        SystemInfoCliCommandPayload payload,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        cancellationToken = timeout.Token;

        try
        {
            var info = await _rpcClient
                .Invoke<SystemInfoPayload, SystemInfoResult>(
                    new SystemInfoPayload(),
                    cancellationToken
                )
                .ConfigureAwait(false);

            _consoleWriter.WriteLine($"Machine: {info.MachineName}");
            _consoleWriter.WriteLine($"OS: {info.OsDescription}");
            _consoleWriter.WriteLine($"Architecture: {info.Architecture}");
            _consoleWriter.WriteLine($".NET: {info.DotNetVersion}");
            _consoleWriter.WriteLine(
                $"Processors: {info.ProcessorCount.ToString(CultureInfo.InvariantCulture)}"
            );
            _consoleWriter.WriteLine($"Server Uptime: {FormatUptime(info.ServerUptime)}");

            return new(0);
        }
        catch (Exception ex)
        {
            _consoleWriter.WriteLine($"An error occurred: {ex.Message}");
            _logger.ZLogError(ex, $"Failed to query local server system info");

            return new(1);
        }
    }

    private static string FormatUptime(TimeSpan uptime)
    {
        var totalDays = (int)uptime.TotalDays;
        return totalDays > 0
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{totalDays}d {uptime.Hours:D2}h {uptime.Minutes:D2}m {uptime.Seconds:D2}s"
            )
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{uptime.Hours:D2}h {uptime.Minutes:D2}m {uptime.Seconds:D2}s"
            );
    }
}
