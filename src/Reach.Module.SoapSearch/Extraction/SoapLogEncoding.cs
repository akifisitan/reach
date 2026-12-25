using System.Text;

namespace Reach.Module.SoapSearch.Extraction;

internal enum SoapLogEncodingMode
{
    Auto,
    Utf8,
    Windows1254,
}

internal static class SoapLogEncoding
{
    public static Encoding Windows1254 { get; } =
        CodePagesEncodingProvider.Instance.GetEncoding(
            1254,
            EncoderFallback.ExceptionFallback,
            DecoderFallback.ExceptionFallback
        )!;

    private static readonly string Utf8MarkerInWindows1254 = Windows1254.GetString(
        "Servis request i aldı:"u8
    );

    public static void CheckBom(ReadOnlySpan<byte> prefix, bool windows1254)
    {
        if (windows1254 && prefix.StartsWith("\uFEFF"u8))
        {
            throw new SoapLogEncodingException(
                "The UTF-8 BOM conflicts with Windows-1254 decoding."
            );
        }

        ReadOnlySpan<byte> utf32BigEndianBom = [0x00, 0x00, 0xfe, 0xff];
        if (
            prefix.StartsWith(Encoding.Unicode.Preamble)
            || prefix.StartsWith(Encoding.BigEndianUnicode.Preamble)
            || prefix.StartsWith(utf32BigEndianBom)
        )
        {
            throw new SoapLogEncodingException("The log has an unsupported UTF-16 or UTF-32 BOM.");
        }
    }

    public static void CheckWindows1254Evidence(ReadOnlySpan<char> line)
    {
        if (
            line.Contains(Utf8MarkerInWindows1254, StringComparison.Ordinal)
            && SoapLogExtractor.TryReadHeader(line, out _, out var message)
            && message.StartsWith(Utf8MarkerInWindows1254, StringComparison.Ordinal)
        )
        {
            throw new SoapLogEncodingException(
                "The UTF-8 inbound marker conflicts with Windows-1254 decoding."
            );
        }
    }
}

internal sealed class SoapLogEncodingException : Exception
{
    public SoapLogEncodingException(string message)
        : base(message) { }
}
