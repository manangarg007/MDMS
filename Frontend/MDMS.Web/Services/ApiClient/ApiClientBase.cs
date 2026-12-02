using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Services.ApiClient;

/// <summary>
/// Shared GET pattern for typed API clients: derive from this class and call GetAsync&lt;T&gt; with a relative endpoint and a stable operation name.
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

    protected async Task<ApiResult<T>> GetAsync<T>(
        string relativeUri,
        string operation,
        CancellationToken cancellationToken = default)
        where T : class
    {
        try
        {
            using var response = await _httpClient.GetAsync(
                relativeUri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogWarning("GET {Operation} returned HTTP 404.", operation);
                return ApiResult<T>.FromNotFound("The requested Backend resource was not found.");
            }

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var problem = await ReadProblemDetailsAsync(response, cancellationToken);
                _logger.LogWarning("GET {Operation} was rejected with HTTP 400.", operation);
                return ApiResult<T>.FromError("The Backend rejected the request. Check the search and filters.", problem);
            }

            if ((int)response.StatusCode >= 500)
            {
                _logger.LogError("GET {Operation} returned HTTP {StatusCode}.", operation, (int)response.StatusCode);
                return ApiResult<T>.FromError("The Backend is temporarily unavailable. Try again.");
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET {Operation} returned HTTP {StatusCode}.", operation, (int)response.StatusCode);
                return ApiResult<T>.FromError("The Backend could not complete the request.");
            }

            var value = await response.Content.ReadFromJsonAsync<T>(SerializerOptions, cancellationToken);
            if (value is null)
            {
                _logger.LogError("GET {Operation} returned an empty response body.", operation);
                return ApiResult<T>.FromError("The Backend returned an empty response.");
            }

            return ApiResult<T>.FromSuccess(value);
        }
        catch (OperationCanceledException exception)
        {
            var timedOut = !cancellationToken.IsCancellationRequested;
            _logger.LogError("GET {Operation} was canceled or timed out ({ExceptionType}).", operation, exception.GetType().Name);
            return ApiResult<T>.FromError(timedOut
                ? "The Backend request timed out. Try again."
                : "The Backend request was canceled.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError("GET {Operation} could not connect to the Backend ({ExceptionType}).", operation, exception.GetType().Name);
            return ApiResult<T>.FromError("The Backend could not be reached. Check that it is running, then retry.");
        }
        catch (JsonException exception)
        {
            _logger.LogError("GET {Operation} returned invalid JSON ({ExceptionType}).", operation, exception.GetType().Name);
            return ApiResult<T>.FromError("The Backend returned data in an unexpected format.");
        }
        catch (Exception exception)
        {
            _logger.LogError("GET {Operation} failed unexpectedly ({ExceptionType}).", operation, exception.GetType().Name);
            return ApiResult<T>.FromError("The Backend request failed. Try again.");
        }
    }

    private static async Task<ProblemDetails?> ReadProblemDetailsAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemDetails>(SerializerOptions, cancellationToken);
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
