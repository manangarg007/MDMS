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
}
