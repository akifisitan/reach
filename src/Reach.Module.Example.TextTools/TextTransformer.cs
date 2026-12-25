using System.Buffers;
using System.Text;
using System.Text.Json;

namespace Reach.Module.Example.TextTools;

internal interface ITextTransformer
{
    string FormatJson(string input);
    string Base64Encode(string input);
    string Base64Decode(string input);
    string UrlEncode(string input);
    string UrlDecode(string input);
}

internal sealed class TextTransformer : ITextTransformer
{
    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true
    );

    public string FormatJson(string input)
    {
        using var document = JsonDocument.Parse(input);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            document.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    public string Base64Encode(string input) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(input));

    public string Base64Decode(string input)
    {
        var bytes = Convert.FromBase64String(input.Trim());
        return StrictUtf8.GetString(bytes);
    }

    public string UrlEncode(string input) => Uri.EscapeDataString(input);

    public string UrlDecode(string input) => Uri.UnescapeDataString(input.Trim('\r', '\n'));
}
