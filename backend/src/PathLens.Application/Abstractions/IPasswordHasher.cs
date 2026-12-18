namespace PathLens.Application.Abstractions;

/// <summary>Hashes and checks stored passwords. A password is never stored or logged in clear text.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string passwordHash, string password);
}
