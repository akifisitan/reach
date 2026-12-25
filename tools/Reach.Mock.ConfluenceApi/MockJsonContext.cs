using System.Text.Json.Serialization;

namespace Reach.Mock.ConfluenceApi;

[JsonSerializable(typeof(MockUser))]
[JsonSerializable(typeof(Content))]
[JsonSerializable(typeof(CreateComment))]
[JsonSerializable(typeof(CommentPage))]
internal sealed partial class MockJsonContext : JsonSerializerContext;
