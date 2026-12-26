using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Reach.Resilience.Tests;

internal sealed class RelayProxy : IAsyncDisposable
{
    private readonly HttpClient client = new();
    private readonly WebApplication app;
    private int commandAttempts;
    private int resultAttempts;
    public bool RejectCommands { get; init; }
    public bool LoseFirstAcknowledgement { get; init; }
    public bool DuplicateResults { get; init; }
    public volatile bool RejectResults;
    public int CommandAttempts => Volatile.Read(ref commandAttempts);
    public int ResultAttempts => Volatile.Read(ref resultAttempts);

    private readonly Action<string> record;

    public RelayProxy(Action<string> record)
    {
        this.record = record;
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        app = builder.Build();
        app.Run(Forward);
    }

    public async Task<Uri> Start(Uri target, CancellationToken token)
    {
        client.BaseAddress = target;
        await app.StartAsync(token);
        return new Uri(app.Urls.Single());
    }

    private async Task Forward(HttpContext context)
    {
        var incoming = context.Request;
        var token = context.RequestAborted;
        var path = incoming.Path + incoming.QueryString.ToString();
        var post = HttpMethods.IsPost(incoming.Method);
        byte[]? body = null;
        var lose = false;
        var duplicate = false;
        if (post)
        {
            using var buffer = new MemoryStream();
            await incoming.Body.CopyToAsync(buffer, token);
            body = buffer.ToArray();
            using var document = JsonDocument.Parse(body);
            var command =
                document.RootElement.GetProperty("container").GetProperty("id").GetInt64() == 1;
            var attempt = command
                ? Interlocked.Increment(ref commandAttempts)
                : Interlocked.Increment(ref resultAttempts);
            record($"{(command ? "Command" : "Result")} post {attempt}");
            if (command ? RejectCommands : RejectResults)
            {
                record("Returning 503");
                context.Response.StatusCode = 503;
                return;
            }
            lose = command && LoseFirstAcknowledgement && attempt == 1;
            duplicate = !command && DuplicateResults;
        }

        async Task<HttpResponseMessage> Send()
        {
            using var request = new HttpRequestMessage(
                post ? HttpMethod.Post : HttpMethod.Get,
                path
            );
            request.Headers.TryAddWithoutValidation(
                "Authorization",
                incoming.Headers.Authorization.ToString()
            );
            if (body != null)
            {
                request.Content = new ByteArrayContent(body);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }
            return await client.SendAsync(request, token);
        }

        using var response = await Send();
        if (response.IsSuccessStatusCode && lose)
        {
            record("Dropping acknowledgement");
            context.Abort();
            return;
        }
        if (response.IsSuccessStatusCode && duplicate)
        {
            record("Duplicating result");
            using var copy = await Send();
            copy.EnsureSuccessStatusCode();
        }
        context.Response.StatusCode = (int)response.StatusCode;
        context.Response.ContentType = response.Content.Headers.ContentType?.ToString();
        await response.Content.CopyToAsync(context.Response.Body, token);
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
        client.Dispose();
    }
}
