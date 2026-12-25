using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Reach.Module.SoapSearch.Discovery;
using Reach.Module.SoapSearch.Extraction;

namespace Reach.Module.SoapSearch;

internal sealed class SoapSearcher
{
    private readonly IOptions<SoapSearchOptions> _options;
    private readonly SoapLogExtractor _extractor;

    public SoapSearcher(IOptions<SoapSearchOptions> options, SoapLogExtractor extractor)
    {
        _options = options;
        _extractor = extractor;
    }

    public async Task<SoapSearchResult> Search(
        SoapSearchRequest request,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            request.Validate();
        }
        catch (ArgumentException ex)
        {
            throw new SoapSearchConfigurationException(ex.Message);
        }

        var settings = GetSettings();
        var limits = settings.GetExtractionLimits();
        var encoding = GetEncodingMode(settings, request.Application);
        var errors = new List<SoapSearchError>();
        var metadataPath = GetFullPath(settings.MetadataFilePath);
        List<WinApplicationMetadata> applications;
        try
        {
            applications = await CachedMetadataLoader
                .Load(metadataPath, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (JsonException)
        {
            throw new SoapSearchConfigurationException("The SOAP metadata file is invalid.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(
                null,
                null,
                SoapSearchOutcome.IncompleteSearch,
                [new(metadataPath, ex.Message)]
            );
        }

        var metadata = applications.FirstOrDefault(x =>
            x.Name.Equals(request.Application, StringComparison.OrdinalIgnoreCase)
        )
            ?? throw new SoapSearchConfigurationException(
                $"Application '{request.Application}' was not found in the metadata file."
            );
        if (
            request.Servers.Any(server =>
                !metadata.Servers.Contains(server, StringComparer.OrdinalIgnoreCase)
            )
        )
        {
            throw new SoapSearchConfigurationException(
                "Selected servers must belong to the application."
            );
        }

        if (
            request.Strategy != SoapSearchStrategy.Archive
            && string.IsNullOrWhiteSpace(settings.LiveServerBasePath)
        )
        {
            throw new SoapSearchConfigurationException("LiveServerBasePath is not configured.");
        }

        if (
            request.Strategy != SoapSearchStrategy.Live
            && (
                string.IsNullOrWhiteSpace(settings.ArchiveServerBasePath)
                || string.IsNullOrWhiteSpace(metadata.ArchiveDirectoryName)
            )
        )
        {
            throw new SoapSearchConfigurationException(
                "Archive root or application archive directory is not configured."
            );
        }

        if (settings.CreationTimeBufferInSeconds < 0 || settings.ZipCreationTimeBufferInSeconds < 0)
        {
            throw new SoapSearchConfigurationException(
                "SOAP log time buffers must be nonnegative."
            );
        }

        var paths = new WinApplicationPathProvider(settings);
        var enumerator = new WinFileEnumerator(settings);
        (string Server, SoapSearchResult Match)? responseOnly = null;
        foreach (var server in request.Servers)
        {
            SoapSearchResult? match = null;
            var roots = new List<string>();
            if (request.Strategy != SoapSearchStrategy.Archive)
            {
                roots.Add(paths.GetLiveServerLogPath(metadata, server));
            }

            if (request.Strategy != SoapSearchStrategy.Live)
            {
                roots.Add(paths.GetArchiveServerLogPath(metadata, server));
            }

            foreach (var root in roots)
            {
                foreach (
                    var file in enumerator.GetFiles(
                        GetFullPath(root),
                        request.StartTime,
                        request.EndTime,
                        errors,
                        cancellationToken
                    )
                )
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var result = file.IsZip
                            ? await SearchZip(
                                    file.FilePath,
                                    request,
                                    enumerator,
                                    match,
                                    limits,
                                    encoding,
                                    cancellationToken
                                )
                                .ConfigureAwait(false)
                            : await ReadLog(
                                    file.FilePath,
                                    _ => new(OpenFile(file.FilePath)),
                                    request.Siid,
                                    match,
                                    limits,
                                    encoding,
                                    false,
                                    cancellationToken
                                )
                                .ConfigureAwait(false);
                        errors.AddRange(result.Errors);
                        match = result;
                        if (result.Request is not null && result.Response is not null)
                        {
                            return result with { Errors = errors };
                        }
                    }
                    catch (Exception ex)
                        when (ex
                                is IOException
                                    or UnauthorizedAccessException
                                    or InvalidDataException
                        )
                    {
                        errors.Add(new(file.FilePath, ex.Message));
                    }
                }
            }

            if (match?.Request is not null)
            {
                errors.Add(
                    new(
                        server,
                        "No complete service response in the candidate logs on this server."
                    )
                );
                return match with { Outcome = SoapSearchOutcome.Partial, Errors = errors };
            }

            if (match?.Response is not null)
            {
                responseOnly ??= (server, match);
            }
        }

        if (responseOnly is { } fallback)
        {
            errors.Add(new(fallback.Server, "No complete service request on the response server."));
            return fallback.Match with { Outcome = SoapSearchOutcome.Partial, Errors = errors };
        }

        return new(
            null,
            null,
            errors.Count > 0 ? SoapSearchOutcome.IncompleteSearch : SoapSearchOutcome.NotFound,
            errors
        );
    }

    public Task<SoapSearchResult> SearchFile(
        string path,
        string siid,
        CancellationToken cancellationToken = default
    ) =>
        ReadLog(
            path,
            _ => new(OpenFile(path)),
            siid,
            null,
            GetSettings().GetExtractionLimits(),
            SoapLogEncodingMode.Auto,
            true,
            cancellationToken
        );

    private async Task<SoapSearchResult> ReadLog(
        string source,
        Func<CancellationToken, ValueTask<Stream>> open,
        string siid,
        SoapSearchResult? previous,
        SoapExtractionLimits limits,
        SoapLogEncodingMode encoding,
        bool reportMissingSide,
        CancellationToken cancellationToken
    )
    {
        async Task<SoapSearchResult> Read(bool windows1254)
        {
            var stream = await open(cancellationToken).ConfigureAwait(false);
            await using var streamScope = stream.ConfigureAwait(false);
            using var reader = new SoapLogReader(stream, windows1254);
            return await _extractor
                .ExtractCandidates(
                    reader,
                    siid,
                    source,
                    previous,
                    limits,
                    reportMissingSide,
                    windows1254,
                    cancellationToken
                )
                .ConfigureAwait(false);
        }

        try
        {
            try
            {
                return await Read(encoding == SoapLogEncodingMode.Windows1254)
                    .ConfigureAwait(false);
            }
            catch (DecoderFallbackException) when (encoding == SoapLogEncodingMode.Auto)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return await Read(windows1254: true).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is SoapLogEncodingException or DecoderFallbackException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var message =
                ex is SoapLogEncodingException
                    ? ex.Message
                    : $"Invalid log bytes for the {encoding} encoding setting.";
            return new(
                previous?.Request,
                previous?.Response,
                previous?.Outcome == SoapSearchOutcome.Partial
                    ? SoapSearchOutcome.Partial
                    : SoapSearchOutcome.IncompleteSearch,
                [new(source, message)]
            );
        }
    }

    private static Stream OpenFile(string path) =>
        new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan
        );

    private async Task<SoapSearchResult> SearchZip(
        string path,
        SoapSearchRequest request,
        WinFileEnumerator enumerator,
        SoapSearchResult? previous,
        SoapExtractionLimits limits,
        SoapLogEncodingMode encoding,
        CancellationToken cancellationToken
    )
    {
        var archive = await ZipFile.OpenReadAsync(path, cancellationToken).ConfigureAwait(false);
        await using var archiveScope = archive.ConfigureAwait(false);
        var errors = new List<SoapSearchError>();
        var match = previous;
        foreach (
            var entry in enumerator.GetZipEntries(
                archive,
                request.StartTime,
                request.EndTime,
                cancellationToken
            )
        )
        {
            var source = $"{path}!{entry.FullName}";
            try
            {
                var result = await ReadLog(
                        source,
                        async ct => await entry.OpenAsync(ct).ConfigureAwait(false),
                        request.Siid,
                        match,
                        limits,
                        encoding,
                        false,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
                errors.AddRange(result.Errors);
                match = result;
                if (result.Request is not null && result.Response is not null)
                {
                    return result with { Errors = errors };
                }
            }
            catch (Exception ex)
                when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                errors.Add(new(source, ex.Message));
            }
        }

        return match is not null
            ? match with
            {
                Errors = errors,
            }
            : new(
                null,
                null,
                errors.Count > 0 ? SoapSearchOutcome.IncompleteSearch : SoapSearchOutcome.NotFound,
                errors
            );
    }

    private SoapSearchOptions GetSettings()
    {
        try
        {
            var settings = _options.Value;
            if (string.IsNullOrWhiteSpace(settings.MetadataFilePath))
            {
                throw new SoapSearchConfigurationException("MetadataFilePath is not configured.");
            }

            return settings;
        }
        catch (Exception ex)
            when (ex is InvalidOperationException or NotSupportedException
                || ex is ArgumentException and not SoapSearchConfigurationException
            )
        {
            throw new SoapSearchConfigurationException("SOAP search settings are invalid.");
        }
    }

    private static string GetFullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception ex)
            when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new SoapSearchConfigurationException("The configured SOAP log path is invalid.");
        }
    }

    private static SoapLogEncodingMode GetEncodingMode(
        SoapSearchOptions settings,
        string application
    )
    {
        var configured = settings
            .ApplicationEncodings.FirstOrDefault(x =>
                x.Key.Equals(application, StringComparison.OrdinalIgnoreCase)
            )
            .Value;
        return configured?.Trim().ToUpperInvariant() switch
        {
            null or "AUTO" => SoapLogEncodingMode.Auto,
            "UTF-8" or "UTF8" => SoapLogEncodingMode.Utf8,
            "WINDOWS-1254" or "CP1254" => SoapLogEncodingMode.Windows1254,
            _ => throw new SoapSearchConfigurationException(
                "SOAP log encoding must be Auto, UTF-8 or Windows-1254."
            ),
        };
    }
}
