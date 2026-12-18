using Microsoft.AspNetCore.Identity;
using IPasswordHasher = PathLens.Application.Abstractions.IPasswordHasher;

namespace PathLens.Infrastructure.Auth;

/// <summary>
/// <see cref="IPasswordHasher"/> on ASP.NET Core Identity's <see cref="PasswordHasher{TUser}"/>
/// (in the shared framework, no extra package). The user argument is not used by that hasher.
/// </summary>
public sealed class AspNetPasswordHasher : IPasswordHasher
{
    private static readonly object NoUser = new();
    private readonly PasswordHasher<object> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(NoUser, password);

    public bool Verify(string passwordHash, string password)
    {
        try
        {
            return _hasher.VerifyHashedPassword(NoUser, passwordHash, password) != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            // Not a hash this hasher wrote: never a match.
            return false;
        }
    }
}
