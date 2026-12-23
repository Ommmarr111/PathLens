namespace PathLens.Application.Auth;

/// <summary>The two roles of the API contract (<c>LoginResponse.user.role</c>; P2 Baseline §4.8).</summary>
public static class Roles
{
    public const string Admin = "admin";
    public const string Viewer = "viewer";
}
