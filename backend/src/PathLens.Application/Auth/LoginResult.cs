namespace PathLens.Application.Auth;

/// <summary>A successful login (OpenAPI <c>LoginResponse</c>).</summary>
public sealed record LoginResult(string AccessToken, int ExpiresInS, string Username, string Role)
{
    public string TokenType => "bearer";
}
