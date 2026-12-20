using bhive.application;
using Microsoft.AspNetCore.Mvc;

namespace bhive.api.Controllers;

internal static class ResultMapping
{
    public static IActionResult ToActionResult<T>(
        this ControllerBase controller, Result<T> result, Func<T, IActionResult> onSuccess)
        where T : notnull => result switch
    {
        Result<T>.Success success => onSuccess(success.Value),
        Result<T>.Forbidden => controller.Forbid(),
        Result<T>.NotFound => controller.NotFound(),
        Result<T>.Validation validation => controller.ValidationProblem(new ValidationProblemDetails(validation.Errors)),
        _ => throw new InvalidOperationException("Unmapped application result.")
    };
}
