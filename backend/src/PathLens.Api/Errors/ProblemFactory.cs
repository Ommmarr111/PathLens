using Microsoft.AspNetCore.Mvc;
using PathLens.Application.Common;

namespace PathLens.Api.Errors;

/// <summary>
/// Builds the ProblemDetails body of every error (Guidelines §6.5):
/// <c>title</c>, <c>status</c>, <c>code</c>, optional <c>detail</c>, and <c>errors</c> for 400 only.
/// </summary>
public static class ProblemFactory
{
    public const string ContentType = "application/problem+json";
    private const string CodeKey = "code";

    public static ProblemDetails Create(int status, string code, string title, string? detail = null)
    {
        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
        problem.Extensions[CodeKey] = code;
        return problem;
    }

    /// <summary>An expected error from an Application service, as an MVC result.</summary>
    public static ObjectResult ToResult(Error error)
    {
        var status = ErrorStatusCodes.For(error.Code);

        ProblemDetails problem = status == StatusCodes.Status400BadRequest && error.Errors is not null
            ? new HttpValidationProblemDetails(error.Errors.ToDictionary(e => e.Key, e => e.Value))
            : new ProblemDetails();

        problem.Status = status;
        problem.Title = error.Title;
        problem.Detail = error.Detail;
        problem.Extensions[CodeKey] = error.Code;

        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { ContentType } };
    }

    /// <summary>The automatic 400 of <c>[ApiController]</c>, in the same shape, with <c>validation_failed</c>.</summary>
    public static IActionResult FromInvalidModelState(ActionContext context)
    {
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation failed",
        };
        problem.Extensions[CodeKey] = ErrorCodes.ValidationFailed;

        return new BadRequestObjectResult(problem) { ContentTypes = { ContentType } };
    }
}
