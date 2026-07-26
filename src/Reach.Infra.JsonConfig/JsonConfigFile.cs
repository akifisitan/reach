using System.Text.Json;
using System.Text.Json.Nodes;

namespace Reach.Infra.JsonConfig;

public interface IJsonConfigFile
{
    JsonObject Read();

    Task SetSectionAsync(
        string sectionName,
        JsonObject section,
        CancellationToken cancellationToken = default
    );
}

public sealed class JsonConfigFile : IJsonConfigFile
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private readonly string _filePath;

    public JsonConfigFile(string filePath)
    {
        _filePath = filePath;
    }

    public JsonObject Read()
    {
        if (!File.Exists(_filePath))
        {
            return new JsonObject();
        }

        try
        {
            return JsonNode.Parse(File.ReadAllText(_filePath)) as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            return new JsonObject();
        }
    }

    public async Task SetSectionAsync(
        string sectionName,
        JsonObject section,
        CancellationToken cancellationToken = default
    )
    {
        var root = Read();

        root[sectionName] = section;

        var directory = Path.GetDirectoryName(_filePath);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(_filePath, root.ToJsonString(WriteOptions), cancellationToken)
            .ConfigureAwait(false);
    }
}
