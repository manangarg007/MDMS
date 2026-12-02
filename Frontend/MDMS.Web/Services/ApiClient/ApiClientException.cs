using System.Net;

namespace MDMS.Web.Services.ApiClient;

public sealed class ApiClientException : Exception
{
    public HttpStatusCode? StatusCode { get; }

    public ApiClientException(string message, HttpStatusCode? statusCode = null, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }
}
