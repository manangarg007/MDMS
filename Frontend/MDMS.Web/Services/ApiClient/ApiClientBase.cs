using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Services.ApiClient;

/// <summary>
/// Shared request handling for typed API clients. Use a relative endpoint and a stable operation name.
/// Query strings and response bodies are deliberately omitted from logs.
/// </summary>
public abstract class ApiClientBase
{
    private static readonly JsonSerializerOptions SerializerOptions = CreateSerializerOptions();
    private readonly HttpClient _httpClient;
    private readonly ILogger _logger;

    protected ApiClientBase(HttpClient httpClient, ILogger logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    protected Task<ApiResult<T>> GetAsync<T>(
        string relativeUri,
        string operation,
        CancellationToken cancellationToken = default)
        where T : class =>
        SendAsync<T>(HttpMethod.Get, relativeUri, null, operation, cancellationToken);

    protected async Task<ApiResult<ApiFileDownload>> GetFileAsync(
        string relativeUri, string operation, string contentType, string fileName, CancellationToken cancellationToken)
    {
        HttpResponseMessage? response = null;
        try
        {
            response = await _httpClient.GetAsync(relativeUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return ApiResult<ApiFileDownload>.FromNotFound("The requested download was not found.");

            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                var problem = status < 500 ? await ReadProblemDetailsAsync(response, cancellationToken) : null;
                problem ??= new ProblemDetails();
                problem.Status = status;
                _logger.LogWarning("Download {Operation} returned HTTP {StatusCode}.", operation, status);
                return ApiResult<ApiFileDownload>.FromError(
                    problem.Detail ?? "The Backend could not complete the download.", problem);
            }

            if (!string.Equals(response.Content.Headers.ContentType?.MediaType, contentType, StringComparison.OrdinalIgnoreCase))
                return ApiResult<ApiFileDownload>.FromError("The Backend returned an unexpected file type.");

            var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var download = new ApiFileDownload(stream, response.Content.Headers.ContentType!.ToString(), fileName, response);
            response = null; // The MVC response owns the upstream response and stream from here.
            return ApiResult<ApiFileDownload>.FromSuccess(download);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ApiResult<ApiFileDownload>.FromError("The Backend download timed out. Try again.");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            _logger.LogWarning("Download {Operation} failed ({ExceptionType}).", operation, exception.GetType().Name);
            return ApiResult<ApiFileDownload>.FromError("The Backend download could not be opened.");
        }
        finally
        {
            response?.Dispose();
        }
    }

    protected Task<ApiResult<T>> SendJsonAsync<T>(
        HttpMethod method,
        string relativeUri,
        object payload,
        string operation,
        CancellationToken cancellationToken = default)
        where T : class =>
        SendAsync<T>(method, relativeUri, payload, operation, cancellationToken);

    protected Task<ApiResult<T>> SendEmptyAsync<T>(
        HttpMethod method,
        string relativeUri,
        string operation,
        CancellationToken cancellationToken = default)
        where T : class =>
        SendAsync<T>(method, relativeUri, null, operation, cancellationToken);

    protected Task<ApiResult<object>> SendJsonForNoContentAsync(
        HttpMethod method, string relativeUri, object payload, string operation, CancellationToken cancellationToken) =>
        SendAsync(method, relativeUri, payload, operation, cancellationToken, new object());

    private async Task<ApiResult<T>> SendAsync<T>(
        HttpMethod method,
        string relativeUri,
        object? payload,
        string operation,
        CancellationToken cancellationToken,
        T? noContentResult = null)
        where T : class
    {
        try
        {
            using var request = new HttpRequestMessage(method, relativeUri);
            if (payload is not null)
                request.Content = JsonContent.Create(payload, options: SerializerOptions);
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogWarning("{Method} {Operation} returned HTTP 404.", method, operation);
                return ApiResult<T>.FromNotFound("The requested Backend resource was not found.");
            }

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var problem = await ReadProblemDetailsAsync(response, cancellationToken);
                _logger.LogWarning("{Method} {Operation} was rejected with HTTP 409.", method, operation);
                return ApiResult<T>.FromError(
                    problem?.Detail ?? "This record changed after it was loaded. Reload the latest data and retry.",
                    problem);
            }

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var problem = await ReadProblemDetailsAsync(response, cancellationToken);
                _logger.LogWarning("{Method} {Operation} was rejected with HTTP 400.", method, operation);
                var message = method == HttpMethod.Get
                    ? "The Backend rejected the request. Check the search and filters."
                    : problem?.Detail ?? "The Backend rejected the changes. Check the form and try again.";
                return ApiResult<T>.FromError(message, problem);
            }

            if ((int)response.StatusCode >= 500)
            {
                _logger.LogError("{Method} {Operation} returned HTTP {StatusCode}.", method, operation, (int)response.StatusCode);
                return ApiResult<T>.FromError("The Backend is temporarily unavailable. Try again.");
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("{Method} {Operation} returned HTTP {StatusCode}.", method, operation, (int)response.StatusCode);
                return ApiResult<T>.FromError("The Backend could not complete the request.");
            }

            if (noContentResult is not null && response.StatusCode == HttpStatusCode.NoContent)
                return ApiResult<T>.FromSuccess(noContentResult);

            var value = await response.Content.ReadFromJsonAsync<T>(SerializerOptions, cancellationToken);
            if (value is null)
            {
                _logger.LogError("{Method} {Operation} returned an empty response body.", method, operation);
                return ApiResult<T>.FromError("The Backend returned an empty response.");
            }

            return ApiResult<T>.FromSuccess(value);
        }
        catch (OperationCanceledException exception)
        {
            var timedOut = !cancellationToken.IsCancellationRequested;
            _logger.LogError("{Method} {Operation} was canceled or timed out ({ExceptionType}).", method, operation, exception.GetType().Name);
            return ApiResult<T>.FromError(timedOut
                ? "The Backend request timed out. Try again."
                : "The Backend request was canceled.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError("{Method} {Operation} could not connect to the Backend ({ExceptionType}).", method, operation, exception.GetType().Name);
            return ApiResult<T>.FromError("The Backend could not be reached. Check that it is running, then retry.");
        }
        catch (JsonException exception)
        {
            _logger.LogError("{Method} {Operation} returned invalid JSON ({ExceptionType}).", method, operation, exception.GetType().Name);
            return ApiResult<T>.FromError("The Backend returned data in an unexpected format.");
        }
        catch (Exception exception)
        {
            _logger.LogError("{Method} {Operation} failed unexpectedly ({ExceptionType}).", method, operation, exception.GetType().Name);
            return ApiResult<T>.FromError("The Backend request failed. Try again.");
        }
    }

    private static async Task<ProblemDetails?> ReadProblemDetailsAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(SerializerOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonSerializerOptions CreateSerializerOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
