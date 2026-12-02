using Microsoft.AspNetCore.Mvc;
using PathLens.Application.Common;

namespace PathLens.Api.Errors;

public static class ResultExtensions
{
    /// <summary>200 with the DTO built by <paramref name="map"/>, or the ProblemDetails of the error.</summary>
    public static IActionResult ToActionResult<T, TDto>(this Result<T> result, Func<T, TDto> map) =>
        result.IsSuccess
            ? new OkObjectResult(map(result.Value))
            : ProblemFactory.ToResult(result.Error);
}
