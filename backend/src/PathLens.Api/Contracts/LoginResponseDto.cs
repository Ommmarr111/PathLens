namespace PathLens.Api.Contracts;

/// <summary>OpenAPI <c>LoginResponse</c>.</summary>
public sealed record LoginResponseDto(string AccessToken, string TokenType, LoginUserDto User);
