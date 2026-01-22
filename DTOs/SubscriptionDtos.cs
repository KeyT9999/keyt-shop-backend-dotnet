namespace KeytShop.Backend.WebApi.DTOs;

public class CreateSubscriptionRequest
{
    public string CustomerEmail { get; set; } = string.Empty;
    public string? ContactZalo { get; set; }
    public string? ContactInstagram { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

public class UpdateSubscriptionRequest
{
    public string? CustomerEmail { get; set; }
    public string? ContactZalo { get; set; }
    public string? ContactInstagram { get; set; }
    public string? ServiceName { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool? PreExpiryNotified { get; set; }
}

public class ImportSubscriptionRequest
{
    public string Data { get; set; } = string.Empty;
}

public class ImportSubscriptionResponse
{
    public int Success { get; set; }
    public int Failed { get; set; }
    public List<string> Errors { get; set; } = new();
}
