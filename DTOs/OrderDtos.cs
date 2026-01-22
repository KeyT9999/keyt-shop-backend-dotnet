using System.ComponentModel.DataAnnotations;

namespace KeytShop.Backend.WebApi.DTOs;

public class CreateOrderRequest
{
    [Required]
    public CustomerDto Customer { get; set; } = new();

    [Required]
    [MinLength(1)]
    public List<OrderItemDto> Items { get; set; } = new();

    public string? Note { get; set; }
    
    public string? ReturnUrl { get; set; } // For PayOS redirect
    public string? CancelUrl { get; set; } // For PayOS redirect
}

public class CustomerDto
{
    [Required]
    public string Name { get; set; } = string.Empty;
    
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;
    
    [Required]
    public string Phone { get; set; } = string.Empty;
}

public class OrderItemDto
{
    [Required]
    public string ProductId { get; set; } = string.Empty;
    
    [Required]
    public int Quantity { get; set; }
    
    // Additional data fields if any (requiredFieldsData)
    public List<RequiredFieldDataDto>? RequiredFieldsData { get; set; }
}

public class RequiredFieldDataDto
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public class UpdateOrderStatusRequest
{
    public string OrderStatus { get; set; } = string.Empty;
    public string? PaymentStatus { get; set; }
    public string? AdminNotes { get; set; }
}

public class OrderResponse
{
    // Simplified order response or full Order object
    public long OrderCode { get; set; }
    public string CheckoutUrl { get; set; } = string.Empty;
    public string QrCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string PaymentStatus { get; set; } = string.Empty;
}
