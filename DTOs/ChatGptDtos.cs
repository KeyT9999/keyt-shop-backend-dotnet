namespace KeytShop.Backend.WebApi.DTOs;

public class GetOtpRequest
{
    public string ChatgptEmail { get; set; } = string.Empty;
}

public class GetOtpResponse
{
    public string Otp { get; set; } = string.Empty;
    public string ChatgptEmail { get; set; } = string.Empty;
}

public class CreateChatGptAccountRequest
{
    public string ChatgptEmail { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
}

public class UpdateChatGptAccountRequest
{
    public string? ChatgptEmail { get; set; }
    public string? SecretKey { get; set; }
}

public class CreateChatGptAccountResponse
{
    public object Account { get; set; } = new();
    public string Otp { get; set; } = string.Empty;
}

public class UpdateChatGptAccountResponse
{
    public object Account { get; set; } = new();
    public string Otp { get; set; } = string.Empty;
}
