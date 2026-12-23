using PathLens.Domain.Evidence;

namespace PathLens.Application.Abstractions;

/// <summary>Stores evidence bundles in <c>evidence_bundle</c> (Phase 2 Baseline §4.1; one bundle per incident).</summary>
public interface IEvidenceRepository
{
    /// <summary>Stores the bundle of an existing incident and returns the JSON body that was stored (the text the analyzers get).</summary>
    Task<string> SaveAsync(EvidenceBundle bundle, CancellationToken cancellationToken);

    /// <summary>Whether the incident exists, and its stored bundle (<c>null</c> when it has none yet).</summary>
    Task<StoredBundleLookup> FindByIncidentAsync(string incidentId, CancellationToken cancellationToken);
}

/// <summary>The result of <see cref="IEvidenceRepository.FindByIncidentAsync"/>. <see cref="Body"/> is the stored JSON of <see cref="Bundle"/>.</summary>
public sealed record StoredBundleLookup(bool IncidentExists, EvidenceBundle? Bundle, string? Body = null);
