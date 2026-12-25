namespace Reach.Module.Example.SystemInfo.Features.SystemInfo;

[JsonSerializable(typeof(SystemInfoPayload))]
[JsonSerializable(typeof(SystemInfoResult))]
internal sealed partial class SystemInfoJsonContext : JsonSerializerContext;
