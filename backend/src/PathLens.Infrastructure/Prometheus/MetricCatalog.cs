using System.Text;
using System.Text.Json;
using PathLens.Application.Options;

namespace PathLens.Infrastructure.Prometheus;

/// <summary>
/// The metric catalogue (Guidelines §9.2, D-020): loads and checks <c>config/metric-catalog.json</c>
/// and builds PromQL from it. Window durations come only from <see cref="MetricsOptions"/>.
/// Label values are escaped and quoted here, so a value can never change the query.
/// </summary>
public sealed class MetricCatalog
{
    public const string SelectorPlaceholder = "{selector}";
    public const string WindowPlaceholder = "{window}";

    /// <summary>The roles a label can play (Guidelines §9.2).</summary>
    public static readonly IReadOnlySet<string> Roles = new HashSet<string>(StringComparer.Ordinal)
    {
        "node", "device", "src_if", "dst", "name",
    };

    private readonly Dictionary<string, MetricCatalogEntry> _entries;

    private MetricCatalog(Dictionary<string, MetricCatalogEntry> entries) => _entries = entries;

    public IReadOnlyCollection<MetricCatalogEntry> Entries => _entries.Values;

    public MetricCatalogEntry this[string canonical] => _entries.TryGetValue(canonical, out var entry)
        ? entry
        : throw new KeyNotFoundException($"Metric '{canonical}' is not in the catalogue.");

    public static MetricCatalog LoadFile(string path) => Parse(File.ReadAllText(path), path);

    /// <summary>Reads and checks the catalogue. Any problem stops with a message naming the metric.</summary>
    public static MetricCatalog Parse(string json, string source = "metric catalogue")
    {
        CatalogFile? file;
        try
        {
            file = JsonSerializer.Deserialize<CatalogFile>(json, JsonOptions);
        }
        catch (JsonException e)
        {
            throw new InvalidOperationException($"{source}: not valid JSON ({e.Message}).", e);
        }

        if (file?.Metrics is null)
        {
            throw new InvalidOperationException($"{source}: 'metrics' is missing.");
        }

        var entries = new Dictionary<string, MetricCatalogEntry>(StringComparer.Ordinal);
        foreach (var raw in file.Metrics)
        {
            var entry = Check(raw, source);
            if (!entries.TryAdd(entry.Canonical, entry))
            {
                throw new InvalidOperationException($"{source}: metric '{entry.Canonical}' appears twice.");
            }
        }

        return new MetricCatalog(entries);
    }

    /// <summary>
    /// PromQL for one metric. <paramref name="labelValues"/> maps a role (for example <c>src_if</c>) to
    /// its values: one value gives <c>label="v"</c>, several give <c>label=~"v1|v2"</c>.
    /// </summary>
    public string BuildQuery(string canonical, IReadOnlyDictionary<string, IReadOnlyList<string>> labelValues, MetricsOptions windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        var entry = AvailableEntry(canonical);
        var query = entry.PromQl!.Replace(SelectorPlaceholder, Selector(entry, labelValues), StringComparison.Ordinal);
        return entry.Window switch
        {
            MetricWindow.Rate => query.Replace(WindowPlaceholder, $"{windows.RateWindowSeconds}s", StringComparison.Ordinal),
            MetricWindow.Loss => query.Replace(WindowPlaceholder, $"{windows.LossWindowSeconds}s", StringComparison.Ordinal),
            _ => query,
        };
    }

    /// <summary>
    /// <c>timestamp(&lt;sample_promql&gt;)</c>: the time of each series' newest sample. The time of an
    /// instant-query result is the evaluation time, so this is how the stale check finds the sample age (D-022, D-023).
    /// </summary>
    public string BuildSampleTimeQuery(string canonical, IReadOnlyDictionary<string, IReadOnlyList<string>> labelValues)
    {
        var entry = AvailableEntry(canonical);
        return "timestamp(" + entry.SamplePromQl!.Replace(SelectorPlaceholder, Selector(entry, labelValues), StringComparison.Ordinal) + ")";
    }

    /// <summary>
    /// <c>&lt;function&gt;((&lt;promql&gt;)[&lt;range&gt;s:&lt;step&gt;s])</c>: the catalogue query as a subquery over a window that ends at
    /// the evaluation time, one point per scrape interval. <paramref name="function"/> is <c>avg_over_time</c>,
    /// <c>max_over_time</c> or <c>count_over_time</c> (general knowledge, PromQL subqueries).
    /// </summary>
    public string BuildWindowQuery(
        string function,
        string canonical,
        IReadOnlyDictionary<string, IReadOnlyList<string>> labelValues,
        MetricsOptions windows,
        int rangeSeconds)
    {
        if (function is not ("avg_over_time" or "max_over_time" or "count_over_time"))
        {
            throw new ArgumentException($"'{function}' is not a window function.", nameof(function));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(rangeSeconds, 1);
        var step = AvailableEntry(canonical).ScrapeIntervalSeconds;
        return $"{function}(({BuildQuery(canonical, labelValues, windows)})[{rangeSeconds}s:{step}s])";
    }

    private MetricCatalogEntry AvailableEntry(string canonical)
    {
        var entry = this[canonical];
        return entry.PromQl is null
            ? throw new InvalidOperationException($"Metric '{canonical}' is not available (no PromQL in the catalogue).")
            : entry;
    }

    private static string Selector(MetricCatalogEntry entry, IReadOnlyDictionary<string, IReadOnlyList<string>> labelValues)
    {
        ArgumentNullException.ThrowIfNull(labelValues);
        var matchers = new List<string>();
        foreach (var (label, value) in entry.Matchers.OrderBy(m => m.Key, StringComparer.Ordinal))
        {
            matchers.Add($"{label}=\"{EscapeString(value)}\"");
        }

        foreach (var (role, values) in labelValues.OrderBy(v => v.Key, StringComparer.Ordinal))
        {
            if (!entry.Labels.TryGetValue(role, out var label))
            {
                throw new ArgumentException($"Metric '{entry.Canonical}' has no label for role '{role}'.", nameof(labelValues));
            }

            if (values.Count == 0)
            {
                throw new ArgumentException($"No values for role '{role}'.", nameof(labelValues));
            }

            matchers.Add(values.Count == 1
                ? $"{label}=\"{EscapeString(values[0])}\""
                : $"{label}=~\"{EscapeString(string.Join('|', values.Select(EscapeRegex)))}\"");
        }

        return "{" + string.Join(',', matchers) + "}";
    }

    private static MetricCatalogEntry Check(RawEntry raw, string source)
    {
        var name = raw.Canonical;
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException($"{source}: a metric has no 'canonical' name.");
        }

        string Problem(string text) => $"{source}: metric '{name}': {text}";

        var window = raw.Window switch
        {
            null => MetricWindow.None,
            "rate" => MetricWindow.Rate,
            "loss" => MetricWindow.Loss,
            _ => throw new InvalidOperationException(Problem($"'window' must be \"rate\", \"loss\" or null, not '{raw.Window}'.")),
        };

        if (raw.ScrapeIntervalS is not > 0)
        {
            throw new InvalidOperationException(Problem("'scrape_interval_s' must be above 0."));
        }

        var labels = raw.Labels ?? [];
        if (labels.Count == 0)
        {
            throw new InvalidOperationException(Problem("'labels' is empty."));
        }

        foreach (var (role, label) in labels)
        {
            if (!Roles.Contains(role))
            {
                throw new InvalidOperationException(Problem($"unknown label role '{role}'."));
            }

            if (!IsLabelName(label))
            {
                throw new InvalidOperationException(Problem($"'{label}' is not a Prometheus label name."));
            }
        }

        var matchers = raw.Matchers ?? [];
        foreach (var (label, value) in matchers)
        {
            if (!IsLabelName(label) || string.IsNullOrEmpty(value))
            {
                throw new InvalidOperationException(Problem($"fixed matcher '{label}' needs a label name and a value."));
            }
        }

        if (raw.PromQl is not null)
        {
            if (!raw.PromQl.Contains(SelectorPlaceholder, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(Problem("'promql' has no {selector}."));
            }

            var hasWindow = raw.PromQl.Contains(WindowPlaceholder, StringComparison.Ordinal);
            if (hasWindow != (window != MetricWindow.None))
            {
                throw new InvalidOperationException(Problem("'promql' must use {window} exactly when 'window' is set."));
            }

            if (raw.SamplePromQl is null
                || !raw.SamplePromQl.Contains(SelectorPlaceholder, StringComparison.Ordinal)
                || raw.SamplePromQl.Contains(WindowPlaceholder, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(Problem("'sample_promql' must be set, with {selector} and without {window}."));
            }
        }
        else if (raw.SamplePromQl is not null)
        {
            throw new InvalidOperationException(Problem("'sample_promql' must be null when 'promql' is null."));
        }

        return new MetricCatalogEntry(name, raw.PromQl, raw.SamplePromQl, window, raw.ScrapeIntervalS.Value, matchers, labels);
    }

    private static bool IsLabelName(string? value) =>
        !string.IsNullOrEmpty(value)
        && (char.IsAsciiLetter(value[0]) || value[0] == '_')
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    /// <summary>Escapes a value for a PromQL double-quoted string.</summary>
    internal static string EscapeString(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);

    /// <summary>Escapes RE2 special characters so a value matches only itself.</summary>
    private static string EscapeRegex(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (@"\.+*?()|[]{}^$".Contains(c))
            {
                builder.Append('\\');
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    private sealed class CatalogFile
    {
        public List<RawEntry>? Metrics { get; set; }
    }

    private sealed class RawEntry
    {
        public string? Canonical { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("promql")]
        public string? PromQl { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("sample_promql")]
        public string? SamplePromQl { get; set; }

        public string? Window { get; set; }

        public int? ScrapeIntervalS { get; set; }

        public Dictionary<string, string>? Matchers { get; set; }

        public Dictionary<string, string>? Labels { get; set; }
    }
}
