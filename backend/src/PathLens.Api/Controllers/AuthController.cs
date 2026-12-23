using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Auth;

namespace PathLens.Api.Controllers;

/// <summary><c>POST /api/auth/login</c>: checks the user and returns a JWT (OpenAPI <c>login</c>, P2 Baseline §4.8).</summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService authService) : ControllerBase
{
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequestDto request, CancellationToken cancellationToken) =>
        (await authService.LoginAsync(request.Username, request.Password, cancellationToken))
            .ToActionResult(result => new LoginResponseDto(
                result.AccessToken,
                result.TokenType,
                result.ExpiresInS,
                new LoginUserDto(result.Username, result.Role)));
}
