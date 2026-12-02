using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Auth;

namespace PathLens.Api.Controllers;

/// <summary><c>POST /api/auth/login</c>: the Phase 1 login stub (OpenAPI <c>login</c>).</summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(LoginService loginService) : ControllerBase
{
    [HttpPost("login")]
    public IActionResult Login(LoginRequestDto request) =>
        loginService
            .Login(request.Username, request.Password)
            .ToActionResult(result => new LoginResponseDto(
                result.AccessToken,
                result.TokenType,
                new LoginUserDto(result.Username, result.Role)));
}
