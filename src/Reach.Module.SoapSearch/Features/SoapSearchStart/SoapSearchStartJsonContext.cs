using System.Text.Json.Serialization;
using Reach.Relay;

namespace Reach.Module.SoapSearch.Features.SoapSearchStart;

[JsonSerializable(typeof(SoapSearchStartPayload))]
[JsonSerializable(typeof(SoapSearchCommand))]
[JsonSerializable(typeof(RelayCommandResult<SoapSearchResult>))]
[JsonSerializable(typeof(CommandOutcome<SoapSearchResult>.Success))]
[JsonSerializable(typeof(CommandOutcome<SoapSearchResult>.Error))]
internal sealed partial class SoapSearchStartJsonContext : JsonSerializerContext;
