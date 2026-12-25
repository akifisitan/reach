using System.Buffers;
using System.Text;
using System.Text.Unicode;

namespace Reach.Module.SoapSearch.Extraction;

internal sealed class SoapLogReader : TextReader
{
    private readonly Stream _stream;
    private readonly bool _windows1254;
    private readonly byte[] _bytes = new byte[8192];
    private int _start;
    private int _end;
    private bool _firstRead = true;
    private bool _eof;
    private bool _invalid;

    public SoapLogReader(Stream stream, bool windows1254)
    {
        _stream = stream;
        _windows1254 = windows1254;
    }

    public override async ValueTask<int> ReadAsync(
        Memory<char> buffer,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(buffer.Length, 2);
        while (!_invalid)
        {
            var remaining = _end - _start;
            // The first read needs enough bytes for a BOM. Only UTF-8 needs
            // that much lookahead in subsequent reads.
            var minimumBytes = _firstRead || !_windows1254 ? 4 : 1;
            if (!_eof && remaining < minimumBytes)
            {
                _bytes.AsSpan(_start, remaining).CopyTo(_bytes);
                _start = 0;
                var read = await _stream
                    .ReadAsync(_bytes.AsMemory(remaining), cancellationToken)
                    .ConfigureAwait(false);
                _end = remaining + read;
                _eof = read == 0;
                if (!_eof && _end < minimumBytes)
                {
                    continue;
                }
            }

            if (_firstRead)
            {
                _firstRead = false;
                var prefix = _bytes.AsSpan(0, _end);
                SoapLogEncoding.CheckBom(prefix, _windows1254);
                if (prefix.StartsWith("\uFEFF"u8))
                {
                    _start = 3;
                }
            }

            if (_windows1254)
            {
                var count = Math.Min(_end - _start, buffer.Length);
                var decoded = SoapLogEncoding.Windows1254.GetChars(
                    _bytes.AsSpan(_start, count),
                    buffer.Span
                );
                _start += count;
                return decoded;
            }

            var status = Utf8.ToUtf16(
                _bytes.AsSpan(_start, _end - _start),
                buffer.Span,
                out var consumed,
                out var written,
                replaceInvalidSequences: false,
                isFinalBlock: _eof
            );
            _start += consumed;
            _invalid = status == OperationStatus.InvalidData;
            if (written > 0)
            {
                // An error after this text matters only if the search needs another read.
                return written;
            }

            if (_eof && !_invalid)
            {
                return 0;
            }
        }

        throw new DecoderFallbackException("Invalid UTF-8 in SOAP log.");
    }
}
