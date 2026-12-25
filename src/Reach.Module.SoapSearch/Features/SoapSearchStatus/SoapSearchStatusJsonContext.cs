using System.Text.Json.Serialization;

namespace Reach.Module.SoapSearch.Features.SoapSearchStatus;

[JsonSerializable(typeof(SoapSearchStatusPayload))]
[JsonSerializable(typeof(CommandStatus<SoapSearchResult>))]
[JsonSerializable(typeof(CommandStatus<SoapSearchResult>.NotFound))]
[JsonSerializable(typeof(CommandStatus<SoapSearchResult>.Ongoing))]
[JsonSerializable(typeof(CommandStatus<SoapSearchResult>.Success))]
[JsonSerializable(typeof(CommandStatus<SoapSearchResult>.Expired))]
[JsonSerializable(typeof(CommandStatus<SoapSearchResult>.Error))]
internal sealed partial class SoapSearchStatusJsonContext : JsonSerializerContext;
