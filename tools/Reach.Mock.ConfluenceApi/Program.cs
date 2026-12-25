using System.Net;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Reach.Mock.ConfluenceApi;

var builder = WebApplication.CreateSlimBuilder(args);
var port = builder.Configuration.GetValue("port", 8090);
builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port));
builder.Services.AddSingleton<MockPages>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, MockJsonContext.Default)
);

await using var app = builder.Build();
app.UseRouting();
app.Use(MockAuthentication.Authorize);
app.MapConfluenceEndpoints();

await app.StartAsync();
var address = app
    .Services.GetRequiredService<IServer>()
    .Features.Get<IServerAddressesFeature>()!
    .Addresses.Single();
Console.WriteLine($"REACH_MOCK_CONFLUENCE_URL={address}/");
await app.WaitForShutdownAsync();
