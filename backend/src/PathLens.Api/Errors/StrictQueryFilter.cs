using Microsoft.AspNetCore.Mvc.Filters;

namespace PathLens.Api.Errors;

/// <summary>
/// Every query parameter in the contract is a single value (D-041). ASP.NET binds an empty or blank value
/// (<c>?start=</c>, <c>?start=%0D</c>) as "not given" and a repeated one (<c>?limit=5&amp;limit=x</c>) from its first value, so
/// such requests were answered 200 instead of 400 (found by the Schemathesis contract tests, FE-8).
/// This filter answers them 400 <c>validation_failed</c>, before model binding.
/// </summary>
public sealed class StrictQueryFilter : IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        foreach (var (name, values) in context.HttpContext.Request.Query)
        {
            if (values.Count > 1)
            {
                context.ModelState.AddModelError(name, "must be given once");
            }
            else if (values.Count == 0 || string.IsNullOrWhiteSpace(values[0]))
            {
                context.ModelState.AddModelError(name, "must not be empty");
            }
        }

        if (!context.ModelState.IsValid)
        {
            context.Result = ProblemFactory.FromInvalidModelState(context);
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
