using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Services.ApiClient;

public abstract class MdmsApiClientBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _httpClient;
    private readonly ILogger _logger;

    protected MdmsApiClientBase(HttpClient httpClient, ILogger logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    protected async Task<T?> GetAsync<T>(string relativePath, CancellationToken cancellationToken = default)
    {
        var normalizedPath = relativePath.TrimStart('/');

        try
        {
            using var response = await _httpClient.GetAsync(normalizedPath, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return default;
            }

            if (!response.IsSuccessStatusCode)
            {
                var errorMessage = await ReadProblemMessageAsync(response, cancellationToken);
                _logger.LogWarning(
                    "Backend API GET {Path} failed with status {StatusCode}: {Message}",
                    normalizedPath,
                    (int)response.StatusCode,
                    errorMessage);

                throw new ApiClientException(errorMessage, response.StatusCode);
            }

            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
        }
        catch (ApiClientException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Backend API GET {Path} timed out.", normalizedPath);
            throw new ApiClientException("The Backend API request timed out.", HttpStatusCode.GatewayTimeout, ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Backend API GET {Path} could not reach the server.", normalizedPath);
            throw new ApiClientException("Unable to reach the MDMS Backend API.", ex.StatusCode, ex);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Backend API GET {Path} returned invalid JSON.", normalizedPath);
            throw new ApiClientException("Received an unexpected response format from the Backend API.", null, ex);
        }
    }

    protected async Task<TResponse> SendAsync<TRequest, TResponse>(
        HttpMethod method,
        string relativePath,
        TRequest requestBody,
        CancellationToken cancellationToken = default)
        where TResponse : class
    {
        var normalizedPath = relativePath.TrimStart('/');

        try
        {
            using var request = new HttpRequestMessage(method, normalizedPath)
            {
                Content = JsonContent.Create(requestBody, options: JsonOptions)
            };
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var problem = await ReadApiProblemAsync(response, cancellationToken);
                var message = problem?.Detail ?? problem?.Title ??
                    $"Backend API returned HTTP {(int)response.StatusCode}.";
                _logger.LogWarning(
                    "Backend API {Method} {Path} failed with status {StatusCode}.",
                    method.Method,
                    normalizedPath,
                    (int)response.StatusCode);
                throw new ApiClientException(
                    message,
                    response.StatusCode,
                    fieldErrors: problem?.Errors);
            }

            var value = await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken);
            if (value is null)
            {
                _logger.LogWarning("Backend API {Method} {Path} returned an empty response body.", method.Method, normalizedPath);
                throw new ApiClientException("The Backend returned an empty response.", response.StatusCode);
            }

            return value;
        }
        catch (ApiClientException)
        {
            throw;
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Backend API {Method} {Path} timed out ({ExceptionType}).", method.Method, normalizedPath, exception.GetType().Name);
            throw new ApiClientException("The Backend API request timed out.", HttpStatusCode.GatewayTimeout, exception);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning("Backend API {Method} {Path} could not be reached ({ExceptionType}).", method.Method, normalizedPath, exception.GetType().Name);
            throw new ApiClientException("Unable to reach the MDMS Backend API.", exception.StatusCode, exception);
        }
        catch (JsonException exception)
        {
            _logger.LogWarning("Backend API {Method} {Path} returned invalid JSON ({ExceptionType}).", method.Method, normalizedPath, exception.GetType().Name);
            throw new ApiClientException("Received an unexpected response format from the Backend API.", null, exception);
        }
    }

    protected static string BuildUrl(string basePath, IEnumerable<KeyValuePair<string, string?>> queryParameters)
    {
        var filtered = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (key, value) in queryParameters)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                filtered[key] = value;
            }
        }

        return filtered.Count == 0
            ? basePath
            : QueryHelpers.AddQueryString(basePath, filtered);
    }

    private static async Task<string> ReadProblemMessageAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions, cancellationToken);
            if (!string.IsNullOrWhiteSpace(problem?.Detail))
            {
                return problem.Detail;
            }

            if (!string.IsNullOrWhiteSpace(problem?.Title))
            {
                return problem.Title;
            }
        }
        catch (JsonException)
        {
            // Fall back to a generic status message when the error body is not ProblemDetails JSON.
        }

        return $"Backend API returned HTTP {(int)response.StatusCode}.";
    }

    private static async Task<ApiProblemDetails?> ReadApiProblemAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ApiProblemDetails>(JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class ApiProblemDetails : ProblemDetails
    {
        public Dictionary<string, string[]>? Errors { get; init; }
    }
}
