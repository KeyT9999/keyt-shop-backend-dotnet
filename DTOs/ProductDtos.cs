using System.ComponentModel.DataAnnotations;
using KeytShop.Backend.WebApi.Models;

namespace KeytShop.Backend.WebApi.DTOs;

public class CreateProductRequest
{
    [Required]
    public string Name { get; set; } = string.Empty;

    [Required]
    public decimal Price { get; set; }

    [Required]
    public string Currency { get; set; } = "VND";

    [Required]
    public string BillingCycle { get; set; } = string.Empty;

    [Required]
    public string Category { get; set; } = string.Empty;

    public int Stock { get; set; } = 0;
    public string Status { get; set; } = "in_stock";
    public int LowStockThreshold { get; set; } = 0;
    public bool IsHot { get; set; }
    public string? Promotion { get; set; }
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public List<string> Images { get; set; } = new();
    public List<string> Features { get; set; } = new();
    public List<ProductOptionDto> Options { get; set; } = new();
    public List<RequiredFieldDto> RequiredFields { get; set; } = new();
    public string? CompletionInstructions { get; set; }
    public bool IsPreloadedAccount { get; set; }
    public List<PreloadedAccountDto> PreloadedAccounts { get; set; } = new();
}

public class UpdateProductRequest
{
    public string? Name { get; set; }
    public decimal? Price { get; set; }
    public string? Currency { get; set; }
    public string? BillingCycle { get; set; }
    public string? Category { get; set; }
    public int? Stock { get; set; }
    public string? Status { get; set; }
    public int? LowStockThreshold { get; set; }
    public bool? IsHot { get; set; }
    public string? Promotion { get; set; }
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public List<string>? Images { get; set; }
    public List<string>? Features { get; set; }
    public List<ProductOptionDto>? Options { get; set; }
    public List<RequiredFieldDto>? RequiredFields { get; set; }
    public string? CompletionInstructions { get; set; }
    public bool? IsPreloadedAccount { get; set; }
    public List<PreloadedAccountDto>? PreloadedAccounts { get; set; }
    public string? PriceChangeReason { get; set; }
}

public class ProductOptionDto
{
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
}

public class RequiredFieldDto
{
    public string Label { get; set; } = string.Empty;
    public string Type { get; set; } = "text";
    public string? Placeholder { get; set; }
    public bool Required { get; set; } = true;
}

public class PreloadedAccountDto
{
    public string Account { get; set; } = string.Empty;
    public bool Used { get; set; } = false;
}
