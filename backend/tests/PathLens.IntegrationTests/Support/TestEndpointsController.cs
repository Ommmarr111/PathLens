using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Errors;
using PathLens.Application.Common;
using PathLens.Domain.Metrics;
using PathLens.Infrastructure.Errors;

namespace PathLens.IntegrationTests.Support;

/// <summary>Test-only endpoints that produce each kind of error and a sample DTO. Not part of the API.</summary>
[ApiController]
[Route("test")]
public sealed class TestEndpointsController : ControllerBase
{
    [HttpGet("errors/{code}")]
    public IActionResult ExpectedError(string code)
    {
        Result<int> result = new Error(code, "Test error");
        return result.ToActionResult(value => value);
    }

    [HttpGet("errors-with-fields")]
    public IActionResult ValidationError()
    {
        Result<int> result = Error.Validation(new Dictionary<string, string[]> { ["to"] = ["must differ from from"] });
        return result.ToActionResult(value => value);
    }

    [HttpGet("throw/{kind}")]
    public IActionResult Throw(string kind) => throw kind switch
    {
        "upstream_unavailable" => new UpstreamUnavailableException("Prometheus", "connection refused"),
        "upstream_timeout" => new UpstreamTimeoutException("Tempo", "timed out"),
        "upstream_error" => new UpstreamErrorException("Prometheus", "bad query"),
        "platform_db_unavailable" => new PlatformDbUnavailableException("connection refused"),
        _ => new InvalidOperationException("secret internal detail"),
    };

    [Authorize]
    [HttpGet("auth/any-role")]
    public IActionResult AnyRole() => Ok(new { User = User.Identity?.Name });

    [Authorize(Roles = "admin")]
    [HttpGet("auth/admin")]
    public IActionResult AdminOnly() => Ok(new { User = User.Identity?.Name });

    [HttpGet("validate")]
    public IActionResult Validate([FromQuery, Range(1, 100)] int limit) => Ok(limit);

    [HttpGet("sample")]
    public SampleDto Sample() => new(
        "L2",
        null,
        ValueStatus.NoData,
        new DateTimeOffset(2026, 12, 10, 16, 3, 21, 512, TimeSpan.FromHours(2)));
}

public sealed record SampleDto(string LinkId, double? UtilPct, ValueStatus Status, DateTimeOffset MeasuredAt);
