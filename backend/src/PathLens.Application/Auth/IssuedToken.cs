namespace PathLens.Application.Auth;

/// <summary>A signed access token and its lifetime in seconds (<c>LoginResponse.expires_in_s</c>).</summary>
public sealed record IssuedToken(string AccessToken, int ExpiresInS);
