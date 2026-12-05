using System.Net;

namespace MDMS.Web.Services.ApiClient;

public sealed class ApiClientException : Exception
{
    public HttpStatusCode? StatusCode { get; }
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; }

    public ApiClientException(
        string message,
        HttpStatusCode? statusCode = null,
        Exception? innerException = null,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        FieldErrors = fieldErrors ?? new Dictionary<string, string[]>();
    }
}
