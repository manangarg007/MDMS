using System.Text.Json;
using MDMS.API.Middleware;
using MDMS.Application.Common.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace MDMS.Tests.Middleware;

public sealed class ConcurrencyConflictMiddlewareTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrencyCollisions_ReturnProblemDetails409(bool efException)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        await using var body = new MemoryStream();
        context.Response.Body = body;
        var problemDetails = services.GetRequiredService<IProblemDetailsService>();
        RequestDelegate next = _ => efException
            ? Task.FromException(new DbUpdateConcurrencyException())
            : Task.FromException(new ConcurrencyConflictException("Zone"));
        var middleware = new ExceptionHandlingMiddleware(
            next,
            NullLogger<ExceptionHandlingMiddleware>.Instance,
            problemDetails);

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body);
        Assert.Equal("concurrency-conflict", json.RootElement.GetProperty("code").GetString());
    }
}
