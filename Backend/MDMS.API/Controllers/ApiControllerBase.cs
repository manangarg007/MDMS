using MDMS.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult BadRequestProblem(string detail) =>
        Problem(
            title: "Invalid request parameters",
            detail: detail,
            statusCode: StatusCodes.Status400BadRequest,
            instance: HttpContext.Request.Path);

    protected IActionResult NotFoundProblem(string detail) =>
        Problem(
            title: "Resource not found",
            detail: detail,
            statusCode: StatusCodes.Status404NotFound,
            instance: HttpContext.Request.Path);

    protected string? ValidatePaginationAndSorting(
        int page,
        int pageSize,
        string sortDirection,
        string? sortBy,
        Func<string?, bool> isAllowedSortField)
    {
        if (page < 1)
        {
            return "Query parameter 'page' must be greater than or equal to 1.";
        }

        if (pageSize < 1 || pageSize > PaginationBounds.MaxPageSize)
        {
            return $"Query parameter 'pageSize' must be between 1 and {PaginationBounds.MaxPageSize}.";
        }

        if (!string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase))
        {
            return "Query parameter 'sortDirection' must be 'asc' or 'desc'.";
        }

        if (!isAllowedSortField(sortBy))
        {
            return $"Query parameter 'sortBy' value '{sortBy}' is not supported for this resource.";
        }

        return null;
    }
}
