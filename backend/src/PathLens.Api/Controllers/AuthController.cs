using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Auth;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Auth;

namespace PathLens.Api.Controllers;

/// <summary>
/// <c>POST /api/auth/login</c> checks the user and issues a JWT, in the body and in an HttpOnly cookie
/// (OpenAPI <c>login</c>, P2 Baseline §4.8, D-078). <c>POST /api/auth/logout</c> deletes that cookie.
/// The only endpoints without a token: they are how a user gets one and lets go of it.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/auth")]
public sealed class AuthController(AuthService authService) : ControllerBase
{
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequestDto request, CancellationToken cancellationToken) =>
        (await authService.LoginAsync(request.Username, request.Password, cancellationToken))
            .ToActionResult(result =>
            {
                TokenCookie.Append(Response, result.AccessToken, result.ExpiresInS);
                return new LoginResponseDto(
                    result.AccessToken,
                    result.TokenType,
                    result.ExpiresInS,
                    new LoginUserDto(result.Username, result.Role));
            });

    /// <summary>Needs no token, so signing out also works after the token has expired.</summary>
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        TokenCookie.Delete(Response);
        return NoContent();
    }
}
