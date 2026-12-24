using System.Diagnostics;

namespace Reach.Relay.LocalFile;

public sealed class LocalFileStartupCheck : IStartupCheck
{
    private readonly LocalFileConfigurationStore _configurationStore;
    private readonly ILogger<LocalFileStartupCheck> _logger;

    public LocalFileStartupCheck(
        LocalFileConfigurationStore configurationStore,
        ILogger<LocalFileStartupCheck> logger
    )
    {
        _configurationStore = configurationStore;
        _logger = logger;
    }

    public async Task Check(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_configurationStore.TryLoad(out var errorMessage))
        {
            throw new RelayConfigurationException(errorMessage);
        }

        var options = _configurationStore.Current;

        try
        {
            await CheckFile(options.LocalToRemoteFilePath, cancellationToken).ConfigureAwait(false);
            await CheckFile(options.RemoteToLocalFilePath, cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException ex)
        {
            throw new RelaySetupRequiredException(
                "A local relay file is missing. Run relay setup again.",
                ex
            );
        }
        catch (Exception ex)
            when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new RelayUnavailableException("A local relay file is unavailable.", ex);
        }

        _logger.ZLogInformation($"Local-file relay configuration verified");
    }

    private static async Task CheckFile(string filePath, CancellationToken cancellationToken)
    {
        var timer = Stopwatch.StartNew();

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using var file = File.Open(
                    filePath,
                    FileMode.Open,
                    FileAccess.ReadWrite,
                    FileShare.ReadWrite
                );
                return;
            }
            catch (IOException ex)
                when (OperatingSystem.IsWindows()
                    && (ex.HResult & 0xFFFF) is 32 or 33
                    && timer.Elapsed < TimeSpan.FromSeconds(10)
                )
            {
                await Task.Delay(100, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
