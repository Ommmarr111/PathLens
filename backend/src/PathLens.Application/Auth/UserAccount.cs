namespace PathLens.Application.Auth;

/// <summary>A row of <c>app_user</c>. <see cref="PasswordHash"/> never leaves the back-end.</summary>
public sealed record UserAccount(string Username, string PasswordHash, string Role);
