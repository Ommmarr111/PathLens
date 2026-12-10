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
        Assert.Empty(Validate(new AuthStubOptions()));
        Assert.Empty(Validate(new CorsOptions { AllowedOrigins = ["http://localhost:5173"] }));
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
    public void Validate_AuthRoleUnknown_IsInvalid()
    {
        Assert.NotEmpty(Validate(new AuthStubOptions { Role = "root" }));
    }

    [Theory]
    [InlineData("localhost:5173")]
    [InlineData("http://localhost:5173/")]
    [InlineData("http://localhost:5173/app")]
    [InlineData("ftp://localhost")]
    public void Validate_CorsOriginMalformed_IsInvalid(string origin)
    {
        Assert.NotEmpty(Validate(new CorsOptions { AllowedOrigins = [origin] }));
    }

    private static List<ValidationResult> Validate(object options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }
}
