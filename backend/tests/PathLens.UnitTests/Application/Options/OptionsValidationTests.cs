using System.ComponentModel.DataAnnotations;
using PathLens.Application.Options;

namespace PathLens.UnitTests.Application.Options;

public class OptionsValidationTests
{
    [Fact]
    public void Validate_DefaultsWithRequiredValues_AreValid()
    {
        Assert.Empty(Validate(new PrometheusOptions { BaseUrl = "http://prometheus:9090" }));
        Assert.Empty(Validate(new TempoOptions
        {
            BaseUrl = "http://tempo:3200",
            Attributes = new TempoAttributesOptions { DbSystem = "db.system.name", PeerAddress = "server.address" },
        }));
        Assert.Empty(Validate(new TopologyHealthOptions()));
        Assert.Empty(Validate(new TraceRecordsOptions()));
        Assert.Empty(Validate(new ServerTimeOptions()));
        Assert.Empty(Validate(new DetectionOptions()));
        Assert.Empty(Validate(new AnalysisOptions()));
        Assert.Empty(Validate(new UptimeOptions()));
        Assert.Empty(Validate(ValidAuth()));
        Assert.Empty(Validate(new CorsOptions { AllowedOrigins = ["http://localhost:5173"] }));
    }

    [Fact]
    public void Validate_DetectionOutOfRange_IsInvalid()
    {
        Assert.NotEmpty(Validate(new DetectionOptions { IntervalSeconds = 0 }));
        Assert.NotEmpty(Validate(new DetectionOptions { WindowSeconds = 4 }));
        Assert.NotEmpty(Validate(new DetectionOptions { SlowMs = 0 }));
        Assert.NotEmpty(Validate(new DetectionOptions { ErrorsPct = 101 }));
        Assert.NotEmpty(Validate(new DetectionOptions { UptimeJob = "" }));
    }

    [Fact]
    public void Validate_AutoAnalyzers_OnlyRulesAndAi()
    {
        var both = new AnalysisOptions { AutoAnalyzers = "rules, ai" };

        Assert.Empty(Validate(both));
        Assert.Equal(["rules", "ai"], both.AutoAnalyzerNames);
        Assert.NotEmpty(Validate(new AnalysisOptions { AutoAnalyzers = "rules,manual" }));
    }

    [Fact]
    public void Validate_AiService_UrlIsOptionalButMustBeHttp()
    {
        Assert.Empty(Validate(new AiServiceOptions()));
        Assert.Empty(Validate(new AiServiceOptions { BaseUrl = "" }));
        Assert.Empty(Validate(new AiServiceOptions { BaseUrl = "http://ai-service:8000" }));
        Assert.NotEmpty(Validate(new AiServiceOptions { BaseUrl = "ai-service:8000" }));
        Assert.NotEmpty(Validate(new AiServiceOptions { TimeoutSeconds = 0 }));
    }

    [Fact]
    public void Validate_PrometheusBaseUrlMissing_IsInvalid()
    {
        Assert.NotEmpty(Validate(new PrometheusOptions()));
    }

    [Fact]
    public void Validate_WarningNotBelowCritical_IsInvalid()
    {
        Assert.NotEmpty(Validate(new TopologyHealthOptions { WarningUtilPct = 95, CriticalUtilPct = 95 }));
    }

    [Fact]
    public void Validate_DefaultLimitAboveMax_IsInvalid()
    {
        Assert.NotEmpty(Validate(new TraceRecordsOptions { DefaultLimit = 101, MaxLimit = 100 }));
    }

    [Theory]
    [InlineData("pg_log", null)]
    [InlineData("other", null)]
    public void Validate_ServerTimeSourceWrongOrWithoutDirectory_IsInvalid(string source, string? directory)
    {
        var options = new ServerTimeOptions { Source = source, PgLog = new PgLogOptions { Directory = directory } };

        Assert.NotEmpty(Validate(options));
    }

    [Theory]
    [InlineData("pg_log", "/pg-log")]
    [InlineData("estimated", null)]
    public void Validate_ServerTimeSource_IsValid(string source, string? directory)
    {
        // B (pg_log) is available since T-17b (D-036); it needs the log folder.
        var options = new ServerTimeOptions { Source = source, PgLog = new PgLogOptions { Directory = directory } };

        Assert.Empty(Validate(options));
    }

    [Theory]
    [InlineData("", "server.address")]
    [InlineData("db.system.name", " ")]
    public void Validate_TempoAttributeMissing_IsInvalid(string dbSystem, string peerAddress)
    {
        var options = new TempoOptions
        {
            BaseUrl = "http://tempo:3200",
            Attributes = new TempoAttributesOptions { DbSystem = dbSystem, PeerAddress = peerAddress },
        };

        Assert.NotEmpty(Validate(options));
    }

    [Fact]
    public void Validate_AuthSigningKeyShorterThan32Bytes_IsInvalid()
    {
        var auth = ValidAuth();
        auth.Jwt.SigningKey = new string('k', 31);
        Assert.NotEmpty(Validate(auth));
    }

    [Fact]
    public void Validate_AuthViewerMissing_IsInvalid()
    {
        var auth = ValidAuth();
        auth.InitialViewer = new InitialUserOptions();
        Assert.NotEmpty(Validate(auth));
    }

    [Fact]
    public void Validate_AuthAdminAndViewerSameName_IsInvalid()
    {
        var auth = ValidAuth();
        auth.InitialViewer.Username = auth.InitialAdmin.Username;
        Assert.NotEmpty(Validate(auth));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1441)]
    public void Validate_AuthLifetimeOutOfRange_IsInvalid(int minutes)
    {
        var auth = ValidAuth();
        auth.Jwt.LifetimeMinutes = minutes;
        Assert.NotEmpty(Validate(auth));
    }

    private static AuthOptions ValidAuth() => new()
    {
        Jwt = new JwtOptions { SigningKey = new string('k', 32) },
        InitialAdmin = new InitialUserOptions { Username = "admin@pathlens.local", Password = "a" },
        InitialViewer = new InitialUserOptions { Username = "viewer@pathlens.local", Password = "v" },
    };

    [Theory]
    [InlineData("localhost:5173")]
    [InlineData("http://localhost:5173/")]
    [InlineData("http://localhost:5173/app")]
    [InlineData("ftp://localhost")]
    public void Validate_CorsOriginMalformed_IsInvalid(string origin)
    {
        Assert.NotEmpty(Validate(new CorsOptions { AllowedOrigins = [origin] }));
    }

    [Fact]
    public void Validate_EvidenceDefaults_AreValidAndParsed()
    {
        var options = new EvidenceOptions();

        Assert.Empty(Validate(options));
        Assert.Equal(["database"], options.DependsOnNodes);
        Assert.Equal(["dns"], options.ExtraHostNodes);
        Assert.Equal(PathLens.Domain.Evidence.Layer.Dns, options.HostLayerMap["dns"]);
    }

    [Theory]
    [InlineData("checkout=network")]
    [InlineData("checkout")]
    [InlineData("=dns")]
    public void Validate_EvidenceHostLayerBad_IsInvalid(string hostLayers)
    {
        Assert.NotEmpty(Validate(new EvidenceOptions { HostLayers = hostLayers }));
    }

    private static List<ValidationResult> Validate(object options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }
}
