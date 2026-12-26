using System.Text.Json;
using Reach.Module.Example.TextTools;

namespace Reach.Module.Tests.TextTools;

internal sealed class TextToolsTests
{
    private readonly TextTransformer _transformer = new();

    [Test]
    public async Task FormatsJsonAndRejectsMalformedInput()
    {
        var formatted = _transformer.FormatJson("{\"b\":1,\"a\":[2,3]}");
        await Assert.That(formatted).Contains("\n");
        await Assert.That(formatted).Contains("\"b\": 1");
        await Assert.That(() => _transformer.FormatJson("{invalid")).Throws<JsonException>();
    }

    [Test]
    public async Task Base64UsesUtf8AndAcceptsPipedInput()
    {
        const string encoded = "aGVsbG8g8J+MjQ==";
        await Assert.That(_transformer.Base64Encode("hello 🌍")).IsEqualTo(encoded);
        await Assert.That(_transformer.Base64Decode(encoded + "\r\n")).IsEqualTo("hello 🌍");
        await Assert
            .That(() => _transformer.Base64Decode("!!!not-base64!!!"))
            .Throws<FormatException>();
    }

    [Test]
    public async Task UrlEncodingEscapesReservedCharacters()
    {
        const string encoded = "a%20b%26c%3Dd%2Fe";
        await Assert.That(_transformer.UrlEncode("a b&c=d/e")).IsEqualTo(encoded);
        await Assert.That(_transformer.UrlDecode(encoded + "\r\n")).IsEqualTo("a b&c=d/e");
    }

    [Test]
    public async Task ReadsPipedInputWhenArgumentIsMissing()
    {
        var io = new FakeTextIo(isRedirected: true, stdin: "aGVsbG8=");
        var exit = await new TextCommandRunner(io).Run(
            null,
            _transformer.Base64Decode,
            TestContext.Current!.Execution.CancellationToken
        );
        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(io.Output).IsEqualTo("hello");
        await Assert.That(io.Error).IsEmpty();
    }

    [Test]
    [Arguments(null)]
    [Arguments("{bad")]
    public async Task ReportsMissingOrInvalidInputOnlyOnStderr(string? input)
    {
        var io = new FakeTextIo(isRedirected: false, stdin: string.Empty);
        var exit = await new TextCommandRunner(io).Run(
            input,
            _transformer.FormatJson,
            TestContext.Current!.Execution.CancellationToken
        );
        await Assert.That(exit).IsEqualTo(1);
        await Assert.That(io.Output).IsEmpty();
        await Assert.That(io.Error).IsNotNullOrWhiteSpace();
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
