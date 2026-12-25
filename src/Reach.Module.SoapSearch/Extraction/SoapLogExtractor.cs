using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Reach.Module.SoapSearch.Extraction;

internal sealed partial class SoapLogExtractor
{
    private const string RequestMarker = "Servis request i aldı:";
    private const string ResponseMarker = "Servis cevap verdi:";
    private readonly ISoapEnvelopeFormatter _formatter;

    public SoapLogExtractor(ISoapEnvelopeFormatter formatter)
    {
        _formatter = formatter;
    }

    public Task<SoapSearchResult> Extract(
        TextReader reader,
        string siid,
        string source = "log",
        CancellationToken cancellationToken = default
    ) =>
        ExtractCore(
            reader,
            siid,
            source,
            null,
            true,
            SoapExtractionLimits.Default,
            false,
            cancellationToken
        );

    // Candidates belong to one server. Archive and rotation order can put a response first.
    public Task<SoapSearchResult> ExtractCandidates(
        TextReader reader,
        string siid,
        string source,
        SoapSearchResult? previous,
        SoapExtractionLimits limits,
        bool reportMissingSide,
        bool windows1254,
        CancellationToken cancellationToken
    ) =>
        ExtractCore(
            reader,
            siid,
            source,
            previous,
            reportMissingSide,
            limits,
            windows1254,
            cancellationToken
        );

    private async Task<SoapSearchResult> ExtractCore(
        TextReader reader,
        string siid,
        string source,
        SoapSearchResult? previous,
        bool reportMissingSide,
        SoapExtractionLimits limits,
        bool windows1254,
        CancellationToken cancellationToken
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siid);
        cancellationToken.ThrowIfCancellationRequested();
        var errors = new List<SoapSearchError>();
        var request = previous?.Request;
        var response = previous?.Response;
        if (request is not null && response is not null)
        {
            return new(request, response, SoapSearchOutcome.Complete, errors);
        }

        EnvelopeBuffer? eventText = null;
        var kind = EventKind.None;
        var lineNumber = 0;
        var eventLine = 0;

        void ReportMalformed(string reason)
        {
            errors.Add(
                new(
                    source,
                    $"Invalid or truncated {kind.ToString().ToLowerInvariant()} envelope: {reason}",
                    eventLine
                )
            );
            eventText = null;
        }

        void FinishEvent()
        {
            if (eventText is null)
            {
                return;
            }

            try
            {
                var envelope = _formatter.Format(
                    eventText.ToString(),
                    requireSoapEnvelope: true,
                    limits
                );
                if (kind == EventKind.Request)
                {
                    request ??= envelope;
                }
                else
                {
                    response ??= envelope;
                }
            }
            catch (XmlException ex)
            {
                ReportMalformed(ex.Message);
            }

            eventText = null;
        }

        try
        {
            // Leave space for the header and message prefix in addition to the envelope.
            var maxLineLength = (int)Math.Min(int.MaxValue, (long)limits.EnvelopeCharacters + 4096);
            await foreach (
                var line in ReadLines(reader, maxLineLength, cancellationToken)
                    .ConfigureAwait(false)
            )
            {
                lineNumber++;
                var text = line.Text.Span;
                if (windows1254)
                {
                    SoapLogEncoding.CheckWindows1254Evidence(text);
                }

                if (eventText is null && !text.Contains(siid, StringComparison.Ordinal))
                {
                    continue;
                }

                if (TryReadHeader(text, out var headerSiid, out var message))
                {
                    FinishEvent();
                    if (request is not null && response is not null)
                    {
                        return new(request, response, SoapSearchOutcome.Complete, errors);
                    }

                    if (!headerSiid.SequenceEqual(siid))
                    {
                        continue;
                    }

                    kind =
                        request is null
                        && message.StartsWith(RequestMarker, StringComparison.Ordinal)
                            ? EventKind.Request
                        : response is null
                        && message.StartsWith(ResponseMarker, StringComparison.Ordinal)
                            ? EventKind.Response
                        : EventKind.None;
                    if (kind == EventKind.None)
                    {
                        continue;
                    }

                    eventLine = lineNumber;
                    eventText = new EnvelopeBuffer(limits);
                    text = message;
                }

                if (eventText is null)
                {
                    continue;
                }

                try
                {
                    if (eventText.Append(text))
                    {
                        FinishEvent();
                    }
                    else if (line.Truncated)
                    {
                        ReportMalformed("Log line character limit exceeded.");
                    }
                }
                catch (XmlException ex)
                {
                    ReportMalformed(ex.Message);
                }

                if (request is not null && response is not null)
                {
                    return new(request, response, SoapSearchOutcome.Complete, errors);
                }
            }

            FinishEvent();
        }
        catch (Exception ex)
            when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // Preserve candidates read before an I/O failure.
            FinishEvent();
            errors.Add(new(source, ex.Message, lineNumber));
        }

        if (reportMissingSide)
        {
            if (request is not null && response is null)
            {
                errors.Add(new(source, "No complete service response in this log file."));
            }
            else if (request is null && response is not null)
            {
                errors.Add(new(source, "No complete service request in this log file."));
            }
        }

        var outcome = (request, response) switch
        {
            (not null, not null) => SoapSearchOutcome.Complete,
            (not null, _) or (_, not null) => SoapSearchOutcome.Partial,
            _ when errors.Count > 0 => SoapSearchOutcome.IncompleteSearch,
            _ => SoapSearchOutcome.NotFound,
        };
        return new(request, response, outcome, errors);
    }

    internal static bool TryReadHeader(
        ReadOnlySpan<char> line,
        out ReadOnlySpan<char> siid,
        out ReadOnlySpan<char> message
    )
    {
        siid = [];
        message = [];
        var matches = Header().EnumerateMatches(line);
        if (!matches.MoveNext())
        {
            return false;
        }

        message = line[matches.Current.Length..];
        if (message.StartsWith("[", StringComparison.Ordinal))
        {
            var end = message.IndexOfAny(']', '\r', '\n');
            if (end > 1 && message[end] == ']')
            {
                siid = message[1..end];
                message = message[(end + 1)..];
            }
        }

        return true;
    }

    // Most lines fit in the read buffer. Only lines spanning reads need a copy.
    // The returned memory is valid until the reader advances.
    private static async IAsyncEnumerable<LogLine> ReadLines(
        TextReader reader,
        int maxLength,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        var buffer = new char[8192];
        var pending = new StringBuilder();
        var truncated = false;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = await reader
                .ReadAsync(buffer.AsMemory(), cancellationToken)
                .ConfigureAwait(false);
            if (count == 0)
            {
                break;
            }

            var start = 0;
            while (start < count)
            {
                var remaining = buffer.AsMemory(start, count - start);
                var newline = remaining.Span.IndexOf('\n');
                var length = newline >= 0 ? newline + 1 : remaining.Length;
                var segment = remaining[..length];
                if (newline >= 0 && pending.Length == 0 && !truncated)
                {
                    yield return new(segment[..Math.Min(length, maxLength)], length > maxLength);
                }
                else
                {
                    var available = Math.Min(maxLength - pending.Length, length);
                    pending.Append(segment.Span[..available]);
                    truncated |= available < length;
                    if (newline >= 0)
                    {
                        yield return new(pending.ToString().AsMemory(), truncated);
                        pending.Clear();
                        truncated = false;
                    }
                }

                start += length;
            }
        }

        if (pending.Length > 0)
        {
            yield return new(pending.ToString().AsMemory(), truncated);
        }
    }

    private readonly record struct LogLine(ReadOnlyMemory<char> Text, bool Truncated);

    private enum EventKind
    {
        None,
        Request,
        Response,
    }

    [GeneratedRegex(
        @"^\[\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2},\d{3}\]\[[^\]\r\n]*\]\[[^\]\r\n]*\]\[[^\]\r\n]*\] - "
    )]
    private static partial Regex Header();
}
