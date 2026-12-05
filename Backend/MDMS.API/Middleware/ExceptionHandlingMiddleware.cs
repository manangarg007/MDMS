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
        var requestPath = context.Request.Path.StartsWithSegments("/api/auth/reset-password")
            ? "/api/auth/reset-password"
            : context.Request.Path.Value;
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (ConcurrencyConflictException ex)
        {
            _logger.LogWarning("Concurrent edit rejected on {Method} {Path}", context.Request.Method, requestPath);
            await WriteProblemAsync(
                context,
                StatusCodes.Status409Conflict,
                "Edit conflict",
                ex.Message,
                "concurrency-conflict");
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrent database update rejected on {Method} {Path}", context.Request.Method, requestPath);
            await WriteProblemAsync(
                context,
                StatusCodes.Status409Conflict,
                "Edit conflict",
                "This record changed after it was loaded. Reload the latest data and retry.",
                "concurrency-conflict");
        }
        catch (AuthFailureException ex)
        {
            _logger.LogWarning("Authentication failure ({Code}) on {Method} {Path}", ex.Code, context.Request.Method, requestPath);
            await WriteProblemAsync(
                context,
                ex.StatusCode,
                "Authentication error",
                ex.Message,
                ex.Code);
        }
        catch (DomainValidationException ex) when (ex.Errors.Count > 0)
        {
            _logger.LogWarning(ex, "Validation error on {Method} {Path}", context.Request.Method, requestPath);
            await WriteValidationProblemAsync(context, ex);
        }
        catch (DomainException ex)
        {
            _logger.LogWarning(ex, "Domain rule violation on {Method} {Path}", context.Request.Method, requestPath);
            await WriteProblemAsync(
                context,
                StatusCodes.Status400BadRequest,
                "Domain validation error",
                ex.Message);
        }
        catch (ResourceNotFoundException ex)
        {
            _logger.LogWarning(ex, "Resource not found on {Method} {Path}", context.Request.Method, requestPath);
            await WriteProblemAsync(
                context,
                StatusCodes.Status404NotFound,
                "Resource not found",
                ex.Message);
        }
        catch (ForbiddenAccessException ex)
        {
            _logger.LogWarning(ex, "Forbidden access on {Method} {Path}", context.Request.Method, requestPath);
            await WriteProblemAsync(
                context,
                StatusCodes.Status403Forbidden,
                "Access denied",
                ex.Message);
        }
        catch (Exception ex)
        {
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            _logger.LogError(ex, "Unhandled exception (traceId: {TraceId}) on {Method} {Path}", traceId, context.Request.Method, requestPath);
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

    private Task WriteValidationProblemAsync(
        HttpContext context,
        DomainValidationException exception)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;

        var validationProblem = new HttpValidationProblemDetails(
            exception.Errors.ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.OrdinalIgnoreCase))
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred.",
            Detail = exception.Message,
            Instance = context.Request.Path
        };
        validationProblem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;

        return _problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = validationProblem
        }).AsTask();
    }
}
