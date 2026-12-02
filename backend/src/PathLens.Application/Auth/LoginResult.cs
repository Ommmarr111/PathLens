namespace PathLens.Application.Auth;

/// <summary>A successful Phase 1 login. <see cref="TokenType"/> becomes a real token type in Phase 2.</summary>
public sealed record LoginResult(string AccessToken, string Username, string Role)
{
    public string TokenType => "stub";
}
