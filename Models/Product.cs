using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace KeytShop.Backend.WebApi.Models;

[BsonIgnoreExtraElements]
public class Product
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("price")]
    public decimal Price { get; set; }

    [BsonElement("currency")]
    public string Currency { get; set; } = "VND";

    [BsonElement("billingCycle")]
    public string? BillingCycle { get; set; }

    [BsonElement("category")]
    public string? Category { get; set; }

    [BsonElement("isHot")]
    public bool IsHot { get; set; }

    [BsonElement("promotion")]
    public string? Promotion { get; set; }

    [BsonElement("features")]
    public List<string> Features { get; set; } = new();

    [BsonElement("description")]
    public string? Description { get; set; }

    [BsonElement("imageUrl")]
    public string? ImageUrl { get; set; }

    [BsonElement("images")]
    public List<string> Images { get; set; } = new();

    [BsonElement("stock")]
    public int Stock { get; set; } = 0;

    [BsonElement("status")]
    public string Status { get; set; } = "in_stock"; // in_stock, out_of_stock, discontinued

    [BsonElement("lowStockThreshold")]
    public int LowStockThreshold { get; set; }

    [BsonElement("options")]
    public List<ProductOption> Options { get; set; } = new();

    [BsonElement("requiredFields")]
    public List<RequiredField> RequiredFields { get; set; } = new();

    [BsonElement("completionInstructions")]
    public string? CompletionInstructions { get; set; }

    [BsonElement("isPreloadedAccount")]
    public bool IsPreloadedAccount { get; set; }

    [BsonElement("preloadedAccounts")]
    public List<PreloadedAccount> PreloadedAccounts { get; set; } = new();

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; }

    [BsonElement("updatedAt")]
    public DateTime UpdatedAt { get; set; }
}

[BsonIgnoreExtraElements]
public class ProductOption
{
    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("price")]
    public decimal Price { get; set; }
}

[BsonIgnoreExtraElements]
public class RequiredField
{
    [BsonElement("label")]
    public string Label { get; set; } = string.Empty;

    [BsonElement("type")]
    public string Type { get; set; } = "text"; // email, text, account

    [BsonElement("placeholder")]
    public string? Placeholder { get; set; }

    [BsonElement("required")]
    public bool Required { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class PreloadedAccount
{
    [BsonElement("account")]
    public string Account { get; set; } = string.Empty;

    [BsonElement("used")]
    public bool Used { get; set; } = false;

    [BsonElement("usedAt")]
    public DateTime? UsedAt { get; set; }

    [BsonElement("usedForOrder")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? UsedForOrderId { get; set; }
}
