using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using MDMS.Application.Common.Interfaces;

namespace MDMS.Infrastructure.Payments;

/// <summary>Razorpay Standard Checkout API integration. Live keys are rejected.</summary>
public sealed class RazorpayGateway : IRazorpayGateway
{
    private readonly HttpClient _httpClient;
    private readonly RazorpayOptions _options;

    public RazorpayGateway(HttpClient httpClient, RazorpayOptions options)
    {
        _httpClient = httpClient;
        _options = options;
    }

    public string KeyId => _options.KeyId;
    public string Currency => _options.Currency;
    public bool IsConfigured =>
        _options.KeyId.StartsWith("rzp_test_", StringComparison.Ordinal) &&
        !string.IsNullOrWhiteSpace(_options.KeySecret) &&
        string.Equals(_options.Currency, "INR", StringComparison.OrdinalIgnoreCase);

    public bool VerifyPaymentSignature(string orderId, string paymentId, string signature)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(orderId) || string.IsNullOrWhiteSpace(paymentId) ||
            string.IsNullOrWhiteSpace(signature)) return false;

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_options.KeySecret));
        var expected = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{orderId}|{paymentId}"));
        try
        {
            var provided = Convert.FromHexString(signature);
            return provided.Length == expected.Length && CryptographicOperations.FixedTimeEquals(expected, provided);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public async Task<RazorpayOrderResponse> CreateOrderAsync(
        RazorpayOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        using var message = CreateRequest(HttpMethod.Post, "orders");
        message.Content = JsonContent.Create(new CreateOrderBody(
            request.AmountPaise,
            request.Currency,
            request.Receipt,
            new Dictionary<string, string> { ["bill_id"] = request.BillId.ToString("D") }));
        using var response = await _httpClient.SendAsync(message, cancellationToken);
        EnsureSuccess(response);
        var wire = await response.Content.ReadFromJsonAsync<OrderWire>(cancellationToken: cancellationToken)
                   ?? throw new InvalidOperationException("Razorpay returned an empty order response.");
        if (string.IsNullOrWhiteSpace(wire.Id) || wire.Amount != request.AmountPaise || wire.Currency != request.Currency)
            throw new InvalidOperationException("Razorpay returned order details that did not match the requested amount.");
        return new RazorpayOrderResponse(wire.Id, wire.Amount, wire.Currency);
    }

    public async Task<RazorpayPaymentDetails> GetPaymentAsync(
        string paymentId,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        using var message = CreateRequest(HttpMethod.Get, $"payments/{Uri.EscapeDataString(paymentId)}");
        using var response = await _httpClient.SendAsync(message, cancellationToken);
        EnsureSuccess(response);
        return await ReadPaymentAsync(response, cancellationToken);
    }

    public async Task<RazorpayPaymentDetails> CapturePaymentAsync(
        string paymentId,
        long amountPaise,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        using var message = CreateRequest(HttpMethod.Post, $"payments/{Uri.EscapeDataString(paymentId)}/capture");
        message.Content = JsonContent.Create(new CaptureBody(amountPaise, _options.Currency));
        using var response = await _httpClient.SendAsync(message, cancellationToken);
        EnsureSuccess(response);
        return await ReadPaymentAsync(response, cancellationToken);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativeUri)
    {
        var message = new HttpRequestMessage(method, relativeUri);
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.KeyId}:{_options.KeySecret}"));
        message.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        return message;
    }

    private static async Task<RazorpayPaymentDetails> ReadPaymentAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var wire = await response.Content.ReadFromJsonAsync<PaymentWire>(cancellationToken: cancellationToken)
                   ?? throw new InvalidOperationException("Razorpay returned an empty payment response.");
        if (string.IsNullOrWhiteSpace(wire.Id) || string.IsNullOrWhiteSpace(wire.OrderId))
            throw new InvalidOperationException("Razorpay returned incomplete payment details.");
        return new RazorpayPaymentDetails(
            wire.Id,
            wire.OrderId,
            wire.Amount,
            wire.Currency,
            wire.Status,
            wire.Method,
            wire.CreatedAt,
            wire.ErrorDescription);
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        // Do not include provider response bodies: they can contain account or payment metadata.
        throw new InvalidOperationException($"Razorpay request failed with HTTP {(int)response.StatusCode}.");
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Configure Razorpay test credentials using Razorpay:KeyId and Razorpay:KeySecret.");
    }

    private sealed record CreateOrderBody(
        [property: JsonPropertyName("amount")] long Amount,
        [property: JsonPropertyName("currency")] string Currency,
        [property: JsonPropertyName("receipt")] string Receipt,
        [property: JsonPropertyName("notes")] Dictionary<string, string> Notes);

    private sealed record CaptureBody(
        [property: JsonPropertyName("amount")] long Amount,
        [property: JsonPropertyName("currency")] string Currency);

    private sealed class OrderWire
    {
        [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
        [JsonPropertyName("amount")] public long Amount { get; init; }
        [JsonPropertyName("currency")] public string Currency { get; init; } = string.Empty;
    }

    private sealed class PaymentWire
    {
        [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
        [JsonPropertyName("order_id")] public string OrderId { get; init; } = string.Empty;
        [JsonPropertyName("amount")] public long Amount { get; init; }
        [JsonPropertyName("currency")] public string Currency { get; init; } = string.Empty;
        [JsonPropertyName("status")] public string Status { get; init; } = string.Empty;
        [JsonPropertyName("method")] public string Method { get; init; } = string.Empty;
        [JsonPropertyName("created_at")] public long CreatedAt { get; init; }
        [JsonPropertyName("error_description")] public string? ErrorDescription { get; init; }
    }
}
