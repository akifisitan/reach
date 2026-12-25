using Reach.Module.Example.TextTools.Features.Base64Decode;
using Reach.Module.Example.TextTools.Features.Base64Encode;
using Reach.Module.Example.TextTools.Features.JsonFormat;
using Reach.Module.Example.TextTools.Features.UrlDecode;
using Reach.Module.Example.TextTools.Features.UrlEncode;

namespace Reach.Module.Example.TextTools;

public static class ServiceCollectionExtensions
{
    public static ModuleBuilder AddExampleTextToolsModule(this ModuleBuilder module)
    {
        module.OnLocalCli(services =>
        {
            services.AddSingleton<ITextIo, ConsoleTextIo>();
            services.AddSingleton<ITextTransformer, TextTransformer>();
            services.AddSingleton<ITextCommandRunner, TextCommandRunner>();
        });

        module.AddRootCliCommand<TextToolsCliCommand>();

        module.AddJsonFormatFeature();
        module.AddBase64EncodeFeature();
        module.AddBase64DecodeFeature();
        module.AddUrlEncodeFeature();
        module.AddUrlDecodeFeature();
        return module;
    }
}
