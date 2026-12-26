using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using PathLens.Application.Abstractions;
using PathLens.Application.Auth;

namespace PathLens.IntegrationTests.Support;

public static class ViewerClient
{
    /// <summary>A client that sends a viewer's token, for tests that are not about the login itself.</summary>
    public static HttpClient CreateViewerClient(this WebApplicationFactory<Program> app) =>
        CreateClient(app, PathLensApiFactory.ViewerUsername, Roles.Viewer);

    /// <summary>The same for an admin.</summary>
    public static HttpClient CreateAdminClient(this WebApplicationFactory<Program> app) =>
        CreateClient(app, PathLensApiFactory.AdminUsername, Roles.Admin);

    private static HttpClient CreateClient(WebApplicationFactory<Program> app, string username, string role)
    {
        var client = app.CreateClient();
        var token = app.Services.GetRequiredService<ITokenIssuer>().Issue(username, role);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return client;
    }
}
