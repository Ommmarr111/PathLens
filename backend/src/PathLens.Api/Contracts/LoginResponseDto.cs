namespace PathLens.Api.Contracts;

/// <summary>OpenAPI <c>LoginResponse</c> (v1.1 adds <c>expires_in_s</c>).</summary>
public sealed record LoginResponseDto(string AccessToken, string TokenType, int ExpiresInS, LoginUserDto User);
