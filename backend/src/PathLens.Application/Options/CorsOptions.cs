using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary>
/// <c>Cors:AllowedOrigins</c>: the only origins the browser may call the API from (Guidelines §6.7, §10).
/// As environment variables: <c>Cors__AllowedOrigins__0</c>, <c>Cors__AllowedOrigins__1</c>, …
/// </summary>
public sealed class CorsOptions : IValidatableObject
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var origin in AllowedOrigins)
        {
            var valid = Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && uri.AbsolutePath == "/"
                && !origin.EndsWith('/');

            if (!valid)
            {
                yield return new ValidationResult(
                    $"'{origin}' is not an origin (scheme://host[:port]).",
                    [nameof(AllowedOrigins)]);
            }
        }
    }
}
