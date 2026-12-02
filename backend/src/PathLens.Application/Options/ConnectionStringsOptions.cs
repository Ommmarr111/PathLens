using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>ConnectionStrings:Platform</c> (Guidelines §10). Required, from the environment.</summary>
public sealed class ConnectionStringsOptions
{
    public const string SectionName = "ConnectionStrings";

    [Required]
    public string Platform { get; set; } = string.Empty;
}
