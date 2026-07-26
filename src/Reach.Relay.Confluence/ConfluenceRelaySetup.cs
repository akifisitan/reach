using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Reach.Infra.ConsolePrompt;
using Reach.Infra.Credentials;
using Reach.Infra.JsonConfig;

namespace Reach.Relay.Confluence;

public sealed class ConfluenceRelaySetup : IRelaySetup
{
    internal const string ConfigFileName = "config.json";
    internal const string CredentialFileName = "confluence.credential";
    internal const string CredentialEntropy = "Reach.ConfluenceCredential.v1";

    private const string BlobPrefix = "reach-relay:v1:";

    public string Name => "confluence";

    public bool IsComplete(string appDataBasePath)
    {
        try
        {
            if (!File.Exists(Path.Combine(appDataBasePath, CredentialFileName)))
            {
                return false;
            }

            IJsonConfigFile configFile = new JsonConfigFile(
                Path.Combine(appDataBasePath, ConfigFileName)
            );

            if (configFile.Read()[ConfluenceOptions.SectionName] is not JsonObject section)
            {
                return false;
            }

            return section[nameof(ConfluenceOptions.LocalToRemotePageId)]?.GetValue<long>() > 0
                && section[nameof(ConfluenceOptions.RemoteToLocalPageId)]?.GetValue<long>() > 0;
        }
        catch (Exception ex)
            when (ex is JsonException or FormatException or InvalidOperationException or IOException
            )
        {
            return false;
        }
    }

    public async Task<int> RunAsync(
        string appDataBasePath,
        CancellationToken cancellationToken = default
    )
    {
        var prompter = new ConsolePrompter();

        Console.WriteLine($"Confluence URL (set at build time): {BuildConfig.BaseUrl}");
        Console.WriteLine();

        long localToRemotePageId;
        long remoteToLocalPageId;

        var side = true;

        if (side)
        {
            Console.WriteLine(
                "Create two Confluence pages first: one for commands (local -> remote), one for results (remote -> local)."
            );

            localToRemotePageId = PromptPageId(prompter, "Commands (local -> remote) page ID");
            remoteToLocalPageId = PromptPageId(prompter, "Results (remote -> local) page ID");
        }
        else
        {
            (localToRemotePageId, remoteToLocalPageId) = PromptBlob(prompter);
        }

        var personalAccessToken = prompter.PromptSecret("Confluence personal access token");

        Console.WriteLine();
        Console.WriteLine("Validating against Confluence...");

        var validationError = await Validate(
                personalAccessToken,
                localToRemotePageId,
                remoteToLocalPageId,
                cancellationToken
            )
            .ConfigureAwait(false);

        if (validationError is not null)
        {
            Console.WriteLine($"Validation failed: {validationError}");

            return 1;
        }

        Directory.CreateDirectory(appDataBasePath);

        var credentialFilePath = Path.Combine(appDataBasePath, CredentialFileName);

        ICredentialFileStore credentialStore = new DpapiCredentialFileStore(
            credentialFilePath,
            CredentialEntropy
        );

        credentialStore.Save(personalAccessToken);

        var configFilePath = Path.Combine(appDataBasePath, ConfigFileName);

        var configFile = new JsonConfigFile(configFilePath);

        await configFile
            .SetSectionAsync(
                ConfluenceOptions.SectionName,
                new JsonObject
                {
                    [nameof(ConfluenceOptions.LocalToRemotePageId)] = localToRemotePageId,
                    [nameof(ConfluenceOptions.RemoteToLocalPageId)] = remoteToLocalPageId,
                    [nameof(ConfluenceOptions.PollDelayMs)] = 5000,
                    [nameof(ConfluenceOptions.Count)] = 100,
                },
                cancellationToken
            )
            .ConfigureAwait(false);

        Console.WriteLine($"Credential saved to {credentialFilePath} (protected for current user)");
        Console.WriteLine($"Configuration saved to {configFilePath}");

        if (side)
        {
            Console.WriteLine();
            Console.WriteLine(
                "Relay connection string (paste it when setting up the remote side):"
            );
            Console.WriteLine(CreateBlob(localToRemotePageId, remoteToLocalPageId));
        }

        Console.WriteLine("Setup complete.");

        return 0;
    }

    private static async Task<string?> Validate(
        string personalAccessToken,
        long localToRemotePageId,
        long remoteToLocalPageId,
        CancellationToken cancellationToken
    )
    {
        using var httpClient = new HttpClient
        {
            BaseAddress = new Uri(BuildConfig.BaseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(15),
        };

        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            personalAccessToken
        );

        try
        {
            using var currentUserResponse = await httpClient
                .GetAsync("confluence/rest/api/user/current", cancellationToken)
                .ConfigureAwait(false);

            if (
                currentUserResponse.StatusCode
                is HttpStatusCode.Unauthorized
                    or HttpStatusCode.Forbidden
            )
            {
                return $"authentication failed ({(int)currentUserResponse.StatusCode}). Check the personal access token.";
            }

            currentUserResponse.EnsureSuccessStatusCode();

            foreach (var pageId in new[] { localToRemotePageId, remoteToLocalPageId })
            {
                using var pageResponse = await httpClient
                    .GetAsync($"confluence/rest/api/content/{pageId}", cancellationToken)
                    .ConfigureAwait(false);

                if (pageResponse.StatusCode == HttpStatusCode.NotFound)
                {
                    return $"page {pageId} not found. Check the page ID.";
                }

                pageResponse.EnsureSuccessStatusCode();
            }

            return null;
        }
        catch (HttpRequestException ex)
        {
            return $"request failed: {ex.Message}";
        }
        catch (TaskCanceledException)
        {
            return "request timed out. Check the Confluence URL and network connectivity.";
        }
    }

    private static string CreateBlob(long localToRemotePageId, long remoteToLocalPageId)
    {
        var node = new JsonObject
        {
            ["localToRemotePageId"] = localToRemotePageId,
            ["remoteToLocalPageId"] = remoteToLocalPageId,
        };

        return BlobPrefix + Base64Url.EncodeToString(Encoding.UTF8.GetBytes(node.ToJsonString()));
    }

    private static (long LocalToRemotePageId, long RemoteToLocalPageId) PromptBlob(
        IConsolePrompter prompter
    )
    {
        while (true)
        {
            var input = prompter.PromptText("Paste the relay connection string");

            if (TryParseBlob(input, out var localToRemotePageId, out var remoteToLocalPageId))
            {
                return (localToRemotePageId, remoteToLocalPageId);
            }

            Console.WriteLine(
                $"Invalid connection string. It should start with '{BlobPrefix}', get it from the local-side setup."
            );
        }
    }

    private static bool TryParseBlob(
        string input,
        out long localToRemotePageId,
        out long remoteToLocalPageId
    )
    {
        localToRemotePageId = 0;
        remoteToLocalPageId = 0;

        if (!input.StartsWith(BlobPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            var json = Encoding.UTF8.GetString(
                Base64Url.DecodeFromChars(input.AsSpan(BlobPrefix.Length))
            );

            var node = JsonNode.Parse(json);

            localToRemotePageId = node?["localToRemotePageId"]?.GetValue<long>() ?? 0;
            remoteToLocalPageId = node?["remoteToLocalPageId"]?.GetValue<long>() ?? 0;
        }
        catch (Exception ex)
            when (ex is FormatException or JsonException or InvalidOperationException)
        {
            return false;
        }

        return localToRemotePageId > 0 && remoteToLocalPageId > 0;
    }

    private static long PromptPageId(IConsolePrompter prompter, string label)
    {
        while (true)
        {
            if (long.TryParse(prompter.PromptText(label), out var pageId) && pageId > 0)
            {
                return pageId;
            }

            Console.WriteLine("Enter a positive numeric page ID.");
        }
    }
}
