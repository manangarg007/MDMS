using System.Diagnostics;
using MDMS.Application.Common.Exceptions;
using MDMS.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IProblemDetailsService _problemDetailsService;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger,
        IProblemDetailsService problemDetailsService)
    {
        _next = next;
        _logger = logger;
        _problemDetailsService = problemDetailsService;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (AuthFailureException ex)
        {
            _logger.LogWarning("Authentication failure ({Code}) on {Method} {Path}", ex.Code, context.Request.Method, context.Request.Path);
            await WriteProblemAsync(
                context,
                ex.StatusCode,
                "Authentication error",
                ex.Message,
                ex.Code);
        }
        catch (DuplicateEmailException ex)
        {
            _logger.LogWarning(ex, "Conflict on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteProblemAsync(
                context,
                StatusCodes.Status409Conflict,
                "Resource conflict",
                ex.Message);
        }
        catch (ForbiddenDomainException ex)
        {
            _logger.LogWarning(ex, "Forbidden operation on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteProblemAsync(
                context,
                StatusCodes.Status403Forbidden,
                "Forbidden",
                ex.Message);
        }
        catch (EntityNotFoundException ex)
        {
            _logger.LogWarning(ex, "Resource not found on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteProblemAsync(
                context,
                StatusCodes.Status404NotFound,
                "Resource not found",
                ex.Message);
        }
        catch (DomainException ex)
        {
            _logger.LogWarning(ex, "Domain rule violation on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteProblemAsync(
                context,
                StatusCodes.Status400BadRequest,
                "Domain validation error",
                ex.Message);
        }
        catch (Exception ex)
        {
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            _logger.LogError(ex, "Unhandled exception (traceId: {TraceId}) on {Method} {Path}", traceId, context.Request.Method, context.Request.Path);
            await WriteProblemAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "Internal server error",
                "An unexpected error occurred while processing the request.");
        }
    }

    private Task WriteProblemAsync(
        HttpContext context,
        int statusCode,
        string title,
        string detail,
        string? code = null)
    {
        context.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problemDetails.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
        if (!string.IsNullOrWhiteSpace(code))
        {
            problemDetails.Extensions["code"] = code;
        }

        return _problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problemDetails
        }).AsTask();
    }
}
