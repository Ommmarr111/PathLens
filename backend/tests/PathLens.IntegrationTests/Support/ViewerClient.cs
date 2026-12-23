using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using PathLens.Application.Abstractions;
using PathLens.Application.Auth;

namespace PathLens.IntegrationTests.Support;

public static class ViewerClient
{
    /// <summary>A client that sends a viewer's token, for tests that are not about the login itself.</summary>
    public static HttpClient CreateViewerClient(this WebApplicationFactory<Program> app)
    {
        var client = app.CreateClient();
        var token = app.Services.GetRequiredService<ITokenIssuer>().Issue(PathLensApiFactory.ViewerUsername, Roles.Viewer);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return client;
    }
}
