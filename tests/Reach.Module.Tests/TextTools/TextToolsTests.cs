using System.Text.Json;
using Reach.Module.Example.TextTools;

namespace Reach.Module.Tests.TextTools;

internal sealed class TextToolsTests
{
    [Test]
    public async Task TransformerHandlesJsonBase64AndUrlRoundTrips()
    {
        var transformer = new TextTransformer();

        var formatted = transformer.FormatJson("{\"b\":1,\"a\":[2,3]}");
        await Assert.That(formatted).Contains("\n");
        await Assert.That(formatted).Contains("\"b\": 1");

        var encodedB64 = transformer.Base64Encode("hello 🌍");
        await Assert.That(transformer.Base64Decode(encodedB64)).IsEqualTo("hello 🌍");
        await Assert.That(transformer.Base64Decode($"{encodedB64}\r\n")).IsEqualTo("hello 🌍");

        var encodedUrl = transformer.UrlEncode("a b&c=d/e");
        await Assert.That(encodedUrl).IsEqualTo("a%20b%26c%3Dd%2Fe");
        await Assert.That(transformer.UrlDecode(encodedUrl)).IsEqualTo("a b&c=d/e");
        await Assert.That(transformer.UrlDecode($"{encodedUrl}\r\n")).IsEqualTo("a b&c=d/e");
    }

    [Test]
    public async Task TransformerRejectsInvalidJsonAndBase64()
    {
        var transformer = new TextTransformer();

        await Assert.That(() => transformer.FormatJson("{invalid")).Throws<JsonException>();
        await Assert
            .That(() => transformer.Base64Decode("!!!not-base64!!!"))
            .Throws<FormatException>();
    }

    [Test]
    public async Task RunnerUsesPositionalArgOrPipedStdinAndWritesErrorsToStderr()
    {
        var token = TestContext.Current!.Execution.CancellationToken;
        var transformer = new TextTransformer();

        // Positional argument
        var positionalIo = new FakeTextIo(isRedirected: false, stdin: string.Empty);
        var positionalRunner = new TextCommandRunner(positionalIo);
        var exit1 = await positionalRunner.Run("hello", transformer.Base64Encode, token);
        await Assert.That(exit1).IsEqualTo(0);
        await Assert.That(positionalIo.Output).IsEqualTo("aGVsbG8=");
        await Assert.That(positionalIo.Error).IsEqualTo(string.Empty);

        // Piped stdin
        var stdinIo = new FakeTextIo(isRedirected: true, stdin: "aGVsbG8=");
        var stdinRunner = new TextCommandRunner(stdinIo);
        var exit2 = await stdinRunner.Run(null, transformer.Base64Decode, token);
        await Assert.That(exit2).IsEqualTo(0);
        await Assert.That(stdinIo.Output).IsEqualTo("hello");
        await Assert.That(stdinIo.Error).IsEqualTo(string.Empty);

        // Missing input
        var missingIo = new FakeTextIo(isRedirected: false, stdin: string.Empty);
        var missingRunner = new TextCommandRunner(missingIo);
        var exit3 = await missingRunner.Run(null, transformer.Base64Encode, token);
        await Assert.That(exit3).IsEqualTo(1);
        await Assert.That(missingIo.Output).IsEqualTo(string.Empty);
        await Assert.That(missingIo.Error).Contains("No input provided");

        // Transform error writes only to stderr
        var errorIo = new FakeTextIo(isRedirected: false, stdin: string.Empty);
        var errorRunner = new TextCommandRunner(errorIo);
        var exit4 = await errorRunner.Run("{bad", transformer.FormatJson, token);
        await Assert.That(exit4).IsEqualTo(1);
        await Assert.That(errorIo.Output).IsEqualTo(string.Empty);
        await Assert.That(errorIo.Error).IsNotNullOrWhiteSpace();
    }

    private sealed class FakeTextIo : ITextIo
    {
        private readonly string _stdin;

        public bool IsInputRedirected { get; }
        public string Output { get; private set; } = string.Empty;
        public string Error { get; private set; } = string.Empty;

        public FakeTextIo(bool isRedirected, string stdin)
        {
            IsInputRedirected = isRedirected;
            _stdin = stdin;
        }

        public Task<string> ReadInput(CancellationToken cancellationToken) =>
            Task.FromResult(_stdin);

        public void WriteOutput(string text)
        {
            Output += text;
        }

        public void WriteError(string message)
        {
            Error += message + Environment.NewLine;
        }
    }
}
