namespace KeytShop.Backend.WebApi.DTOs;

public class CreatePaymentRequest
{
    public string OrderId { get; set; } = string.Empty;
}

public class PayOSWebhookRequest
{
    public string? Code { get; set; }
    public string? Desc { get; set; }
    public bool? Success { get; set; }
    public WebhookDataDto? Data { get; set; }
    public string? Signature { get; set; }
}

public class WebhookDataDto
{
    public string? Code { get; set; }
    public string? Desc { get; set; }
    public int Amount { get; set; }
    public string? Description { get; set; }
    public long OrderCode { get; set; }
    public string? PaymentLinkId { get; set; }
    public string? Reference { get; set; }
    public string? TransactionDateTime { get; set; }
    public string? Currency { get; set; }
    public string? CancelUrl { get; set; }
    public string? ReturnUrl { get; set; }
    public string? CounterAccountBankId { get; set; }
    public string? CounterAccountBankName { get; set; }
    public string? CounterAccountName { get; set; }
    public string? CounterAccountNumber { get; set; }
    public string? VirtualAccountName { get; set; }
    public string? VirtualAccountNumber { get; set; }
    public string? Status { get; set; }
}

public class PaymentInfoResponse
{
    public bool Success { get; set; }
    public OrderInfoDto? Order { get; set; }
    public object? PaymentInfo { get; set; }
}

public class OrderInfoDto
{
    public string? Id { get; set; }
    public string? OrderStatus { get; set; }
    public string? PaymentStatus { get; set; }
    public string? CheckoutUrl { get; set; }
    public string? QrCode { get; set; }
}

public class PayOSTestResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public Dictionary<string, string> Config { get; set; } = new();
}
