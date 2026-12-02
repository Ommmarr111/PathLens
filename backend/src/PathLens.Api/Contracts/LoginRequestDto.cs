namespace PathLens.Api.Contracts;

/// <summary>OpenAPI <c>LoginRequest</c>. Validated in Application, so both fields may arrive empty.</summary>
public sealed record LoginRequestDto(string? Username, string? Password);
