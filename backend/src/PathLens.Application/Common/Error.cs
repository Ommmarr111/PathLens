namespace PathLens.Application.Common;

/// <summary>
/// An expected error returned by an Application service (Guidelines §6.5).
/// <paramref name="Errors"/> holds field → messages and is used for 400 responses only.
/// </summary>
public sealed record Error(
    string Code,
    string Title,
    string? Detail = null,
    IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public static Error Validation(IReadOnlyDictionary<string, string[]> errors) =>
        new(ErrorCodes.ValidationFailed, "Validation failed", Errors: errors);
}
