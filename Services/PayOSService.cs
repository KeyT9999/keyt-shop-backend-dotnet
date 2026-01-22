using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using KeytShop.Backend.WebApi.Settings;
using Microsoft.Extensions.Options;

namespace KeytShop.Backend.WebApi.Services;

public interface IPayOSService
{
    Task<PayOSResponse<PaymentLinkData>> CreatePaymentLink(CreatePaymentLinkRequest request);
    Task<PayOSResponse<PaymentLinkData>> GetPaymentInfo(long orderCode);
    Task<PayOSResponse<bool>> CancelPaymentLink(long orderCode, string? reason = null);
    bool VerifySignature(WebhookData data, string signature);
}

public class PayOSService : IPayOSService
{
    private readonly PayOSSettings _settings;
    private readonly HttpClient _httpClient;
    private const string BaseUrl = "https://api-merchant.payos.vn";

    public PayOSService(IOptions<PayOSSettings> settings, HttpClient httpClient)
    {
        _settings = settings.Value;
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri(BaseUrl);
        _httpClient.Timeout = TimeSpan.FromSeconds(30);
    }

    private string CreateSignature(string queryString)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_settings.ChecksumKey);
        var inputBytes = Encoding.UTF8.GetBytes(queryString);
        using var hmac = new HMACSHA256(keyBytes);
        var hashBytes = hmac.ComputeHash(inputBytes);
        return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
    }

    private string CreateSignatureFromObject(object data)
    {
        var json = JsonSerializer.Serialize(data);
        var dict = JsonSerializer.Deserialize<Dictionary<string, object>>(json);
        
        if (dict == null) return string.Empty;

        // Sort keys and filter out nulls or empty (similar to JS logic)
        // Note: JS login in snippet: sortedKeys.map(key => key=value).join('&')
        // We need to carefully matching the JS logic which sorts keys.
        
        var sortedKeys = dict.Keys.OrderBy(k => k).ToList();
        var queryParts = new List<string>();

        foreach (var key in sortedKeys)
        {
            var value = dict[key];
            // JS: `${key}=${data[key]}`
            // Be careful with nested objects or arrays if any. JS implementation seems shallow for signature usually?
            // The JS snippet shows: const queryString = sortedKeys.map((key) => `${key}=${data[key]}`).join('&');
            // It relies on string conversion of values.
            if (value != null)
            {
                 queryParts.Add($"{key}={value}");
            }
        }
        
        var queryString = string.Join("&", queryParts);
        return CreateSignature(queryString);
    }

    public async Task<PayOSResponse<PaymentLinkData>> CreatePaymentLink(CreatePaymentLinkRequest request)
    {
        // Limit description to 9 characters for non-linked bank accounts (matching Node.js)
        var description = request.description.Length > 9 
            ? request.description.Substring(0, 9) 
            : request.description;

        // Create query string: alpha sort keys (matching Node.js logic exactly)
        var props = new SortedDictionary<string, string>
        {
             { "amount", request.amount.ToString() },
             { "cancelUrl", request.cancelUrl },
             { "description", description },
             { "orderCode", request.orderCode.ToString() },
             { "returnUrl", request.returnUrl }
        };
        var queryString = string.Join("&", props.Select(p => $"{p.Key}={p.Value}"));
        var signature = CreateSignature(queryString);

        // Update request with truncated description and signature
        request.description = description;
        request.signature = signature;
        
        // Add headers
        var requestMessage = new HttpRequestMessage(HttpMethod.Post, "/v2/payment-requests")
        {
            Content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json")
        };
        requestMessage.Headers.Add("x-client-id", _settings.ClientId);
        requestMessage.Headers.Add("x-api-key", _settings.ApiKey);

        var response = await _httpClient.SendAsync(requestMessage);
        var content = await response.Content.ReadAsStringAsync();
        
        var result = JsonSerializer.Deserialize<PayOSResponse<PaymentLinkData>>(content);
        if (result == null || result.code != "00")
        {
            throw new Exception($"PayOS Error: {result?.desc ?? "Unknown"}");
        }
        
        return result;
    }

    public async Task<PayOSResponse<PaymentLinkData>> GetPaymentInfo(long orderCode)
    {
        var requestMessage = new HttpRequestMessage(HttpMethod.Get, $"/v2/payment-requests/{orderCode}");
        requestMessage.Headers.Add("x-client-id", _settings.ClientId);
        requestMessage.Headers.Add("x-api-key", _settings.ApiKey);

        var response = await _httpClient.SendAsync(requestMessage);
        var content = await response.Content.ReadAsStringAsync();
        
        var result = JsonSerializer.Deserialize<PayOSResponse<PaymentLinkData>>(content);
         if (result == null || result.code != "00")
        {
            throw new Exception($"PayOS Error: {result?.desc ?? "Unknown"}");
        }
        return result;
    }

    public async Task<PayOSResponse<bool>> CancelPaymentLink(long orderCode, string? reason = null)
    {
        var body = reason != null ? new { cancellationReason = reason } : (object)new { };
        var requestMessage = new HttpRequestMessage(HttpMethod.Post, $"/v2/payment-requests/{orderCode}/cancel")
        {
             Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        requestMessage.Headers.Add("x-client-id", _settings.ClientId);
        requestMessage.Headers.Add("x-api-key", _settings.ApiKey);

        var response = await _httpClient.SendAsync(requestMessage);
        var content = await response.Content.ReadAsStringAsync();
        
        // Deserialize might return data: null for cancel?
        // Let's assume standard response structure
        var result = JsonSerializer.Deserialize<PayOSResponse<bool>>(content); // PayOS might return data as object or null
         if (result == null || result.code != "00")
        {
             throw new Exception($"PayOS Error: {result?.desc ?? "Unknown"}");
        }
        return result;
    }

    public bool VerifySignature(WebhookData data, string signature)
    {
        if (string.IsNullOrEmpty(_settings.ChecksumKey))
        {
            return false;
        }

        // Match Node.js logic: sort keys alphabetically and create query string
        // Node.js: sortedKeys.map((key) => `${key}=${data[key]}`).join('&')
        var dict = new SortedDictionary<string, string>();
        
        // Add all non-null/non-empty fields (matching Node.js behavior)
        if (data.amount > 0) dict["amount"] = data.amount.ToString();
        if (!string.IsNullOrEmpty(data.cancelUrl)) dict["cancelUrl"] = data.cancelUrl;
        if (!string.IsNullOrEmpty(data.code)) dict["code"] = data.code;
        if (!string.IsNullOrEmpty(data.counterAccountBankId)) dict["counterAccountBankId"] = data.counterAccountBankId;
        if (!string.IsNullOrEmpty(data.counterAccountBankName)) dict["counterAccountBankName"] = data.counterAccountBankName;
        if (!string.IsNullOrEmpty(data.counterAccountName)) dict["counterAccountName"] = data.counterAccountName;
        if (!string.IsNullOrEmpty(data.counterAccountNumber)) dict["counterAccountNumber"] = data.counterAccountNumber;
        if (!string.IsNullOrEmpty(data.currency)) dict["currency"] = data.currency;
        if (!string.IsNullOrEmpty(data.desc)) dict["desc"] = data.desc;
        if (!string.IsNullOrEmpty(data.description)) dict["description"] = data.description;
        if (data.orderCode > 0) dict["orderCode"] = data.orderCode.ToString();
        if (!string.IsNullOrEmpty(data.paymentLinkId)) dict["paymentLinkId"] = data.paymentLinkId;
        if (!string.IsNullOrEmpty(data.reference)) dict["reference"] = data.reference;
        if (!string.IsNullOrEmpty(data.returnUrl)) dict["returnUrl"] = data.returnUrl;
        if (!string.IsNullOrEmpty(data.transactionDateTime)) dict["transactionDateTime"] = data.transactionDateTime;
        if (!string.IsNullOrEmpty(data.virtualAccountName)) dict["virtualAccountName"] = data.virtualAccountName;
        if (!string.IsNullOrEmpty(data.virtualAccountNumber)) dict["virtualAccountNumber"] = data.virtualAccountNumber;
        
        // Create query string: key=value&key2=value2 (sorted alphabetically)
        var queryString = string.Join("&", dict.Select(p => $"{p.Key}={p.Value}"));
        var computed = CreateSignature(queryString);
        
        return computed.Equals(signature, StringComparison.OrdinalIgnoreCase);
    }
}

public class PayOSResponse<T>
{
    public string code { get; set; } = string.Empty;
    public string desc { get; set; } = string.Empty;
    public T? data { get; set; }
    public string? signature { get; set; }
}

public class PaymentLinkData
{
    public string bin { get; set; } = string.Empty;
    public string accountNumber { get; set; } = string.Empty;
    public string accountName { get; set; } = string.Empty;
    public int amount { get; set; }
    public string description { get; set; } = string.Empty;
    public long orderCode { get; set; }
    public string status { get; set; } = string.Empty;
    public string checkoutUrl { get; set; } = string.Empty;
    public string qrCode { get; set; } = string.Empty;
    public string paymentLinkId { get; set; } = string.Empty;
}

public class CreatePaymentLinkRequest
{
    public long orderCode { get; set; }
    public int amount { get; set; }
    public string description { get; set; } = string.Empty;
    public string cancelUrl { get; set; } = string.Empty;
    public string returnUrl { get; set; } = string.Empty;
    public string signature { get; set; } = string.Empty;
    public BuyerInfo? buyerInfo { get; set; }
    public List<ItemData>? items { get; set; }
}

public class BuyerInfo 
{
    public string buyerName { get; set; } = string.Empty;
    public string buyerEmail { get; set; } = string.Empty;
    public string buyerPhone { get; set; } = string.Empty;
}

public class ItemData
{
    public string name { get; set; } = string.Empty;
    public int quantity { get; set; }
    public int price { get; set; }
}

public class WebhookData
{
    public string code { get; set; } = string.Empty;
    public string desc { get; set; } = string.Empty; // Success
    public int amount { get; set; }
    public string description { get; set; } = string.Empty;
    public long orderCode { get; set; }
    public string paymentLinkId { get; set; } = string.Empty;
    public string reference { get; set; } = string.Empty;
    public string transactionDateTime { get; set; } = string.Empty;
    public string currency { get; set; } = string.Empty;
    public string cancelUrl { get; set; } = string.Empty; // Sometimes included?
    public string returnUrl { get; set; } = string.Empty;
    // Add extra fields that might appear in webhook content for verification
    public string counterAccountBankId { get; set; } = string.Empty;
    public string counterAccountBankName { get; set; } = string.Empty;
    public string counterAccountName { get; set; } = string.Empty;
    public string counterAccountNumber { get; set; } = string.Empty;
    public string virtualAccountName { get; set; } = string.Empty;
    public string virtualAccountNumber { get; set; } = string.Empty;

}
