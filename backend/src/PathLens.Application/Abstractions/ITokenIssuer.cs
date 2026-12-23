using PathLens.Application.Auth;

namespace PathLens.Application.Abstractions;

/// <summary>Issues the signed access token (JWT) of a logged-in user.</summary>
public interface ITokenIssuer
{
    IssuedToken Issue(string username, string role);
}
