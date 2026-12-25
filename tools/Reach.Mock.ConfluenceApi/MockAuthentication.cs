using System.Net.Http.Headers;

namespace Reach.Mock.ConfluenceApi;

internal static class MockAuthentication
{
    private const string Token = "reach-local-mock-token";

    public static async Task Authorize(HttpContext context, RequestDelegate next)
    {
        if (context.GetEndpoint() is RouteEndpoint && !HasValidToken(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers.WWWAuthenticate = "Bearer";
            return;
        }

        await next(context);
    }

    private static bool HasValidToken(HttpRequest request) =>
        AuthenticationHeaderValue.TryParse(request.Headers.Authorization.ToString(), out var auth)
        && string.Equals(auth.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
        && auth.Parameter == Token;
}
