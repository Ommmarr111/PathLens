using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>Tempo:Attributes:*</c> (D-024; names in <c>/contracts/span-attributes.md</c>).</summary>
public sealed class TempoAttributesOptions
{
    /// <summary>Attribute that marks a DB CLIENT span (<c>db.system.name</c>).</summary>
    [Required]
    public string DbSystem { get; set; } = string.Empty;

    /// <summary>Attribute that names the database server; resolved to a node through the alias table (<c>server.address</c>).</summary>
    [Required]
    public string PeerAddress { get; set; } = string.Empty;
}
