using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Services.ApiClient;

public enum ApiResultState
{
    Success,
    NotFound,
    Error
}

public sealed record ApiResult<T>(
    ApiResultState State,
    T? Value = default,
    string? Message = null,
    ProblemDetails? Problem = null)
{
    public bool Success => State == ApiResultState.Success;
    public bool NotFound => State == ApiResultState.NotFound;
    public bool Error => State == ApiResultState.Error;

    public static ApiResult<T> FromSuccess(T value) => new(ApiResultState.Success, value);

    public static ApiResult<T> FromNotFound(string message) => new(ApiResultState.NotFound, Message: message);

    public static ApiResult<T> FromError(string message, ProblemDetails? problem = null) =>
        new(ApiResultState.Error, Message: message, Problem: problem);
}
