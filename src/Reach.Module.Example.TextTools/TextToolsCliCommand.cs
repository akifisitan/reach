using System.CommandLine;
using Reach.Module.Example.TextTools.Features.Base64Decode;
using Reach.Module.Example.TextTools.Features.Base64Encode;
using Reach.Module.Example.TextTools.Features.JsonFormat;
using Reach.Module.Example.TextTools.Features.UrlDecode;
using Reach.Module.Example.TextTools.Features.UrlEncode;

namespace Reach.Module.Example.TextTools;

internal sealed class TextToolsCliCommand : IRootCliCommand
{
    private readonly JsonFormatCliCommand _jsonFormat;
    private readonly Base64EncodeCliCommand _base64Encode;
    private readonly Base64DecodeCliCommand _base64Decode;
    private readonly UrlEncodeCliCommand _urlEncode;
    private readonly UrlDecodeCliCommand _urlDecode;

    public TextToolsCliCommand(
        JsonFormatCliCommand jsonFormat,
        Base64EncodeCliCommand base64Encode,
        Base64DecodeCliCommand base64Decode,
        UrlEncodeCliCommand urlEncode,
        UrlDecodeCliCommand urlDecode
    )
    {
        _jsonFormat = jsonFormat;
        _base64Encode = base64Encode;
        _base64Decode = base64Decode;
        _urlEncode = urlEncode;
        _urlDecode = urlDecode;
    }

    public Command CreateCommand(ICliCommandExecutor executor)
    {
        var command = new Command("text", "Transform text locally without running daemons");
        _jsonFormat.AddTo(command, executor);
        _base64Encode.AddTo(command, executor);
        _base64Decode.AddTo(command, executor);
        _urlEncode.AddTo(command, executor);
        _urlDecode.AddTo(command, executor);
        return command;
    }
}
