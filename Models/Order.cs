using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace KeytShop.Backend.WebApi.Models;

[BsonIgnoreExtraElements]
public class Order
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("orderCode")]
    public long OrderCode { get; set; }

    [BsonElement("userId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? UserId { get; set; }

    [BsonElement("customer")]
    public CustomerInfo Customer { get; set; } = new();

    [BsonElement("items")]
    public List<OrderItem> Items { get; set; } = new();

    [BsonElement("totalAmount")]
    public decimal TotalAmount { get; set; }

    [BsonElement("orderStatus")]
    public string OrderStatus { get; set; } = "pending"; // pending, confirmed, processing, completed, cancelled

    [BsonElement("paymentStatus")]
    public string PaymentStatus { get; set; } = "pending"; // pending, paid, failed

    [BsonElement("note")]
    public string? Note { get; set; }

    [BsonElement("confirmedAt")]
    public DateTime? ConfirmedAt { get; set; }

    [BsonElement("confirmedBy")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? ConfirmedBy { get; set; }

    [BsonElement("processingAt")]
    public DateTime? ProcessingAt { get; set; }

    [BsonElement("completedAt")]
    public DateTime? CompletedAt { get; set; }

    [BsonElement("adminNotes")]
    public string? AdminNotes { get; set; }

    [BsonElement("payosOrderCode")]
    public long? PayosOrderCode { get; set; }

    [BsonElement("paymentLinkId")]
    public string? PaymentLinkId { get; set; }

    [BsonElement("checkoutUrl")]
    public string? CheckoutUrl { get; set; }
    
    [BsonElement("qrCode")]
    public string? QrCode { get; set; }

    [BsonElement("paymentReminderSentAt")]
    public DateTime? PaymentReminderSentAt { get; set; }

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; }

    [BsonElement("updatedAt")]
    public DateTime UpdatedAt { get; set; }
}

[BsonIgnoreExtraElements]
public class CustomerInfo
{
    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("email")]
    public string Email { get; set; } = string.Empty;

    [BsonElement("phone")]
    public string Phone { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public class OrderItem
{
    [BsonElement("productId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string ProductId { get; set; } = string.Empty;

    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("price")]
    public decimal Price { get; set; }

    [BsonElement("currency")]
    public string Currency { get; set; } = "VND";

    [BsonElement("quantity")]
    public int Quantity { get; set; }

    [BsonElement("requiredFieldsData")]
    public List<RequiredFieldData> RequiredFieldsData { get; set; } = new();

    [BsonElement("feedback")]
    public OrderFeedback? Feedback { get; set; }

    [BsonElement("deliveredAccount")]
    public string? DeliveredAccount { get; set; }
}

[BsonIgnoreExtraElements]
public class RequiredFieldData
{
    [BsonElement("label")]
    public string Label { get; set; } = string.Empty;

    [BsonElement("value")]
    public string Value { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public class OrderFeedback
{
    [BsonElement("rating")]
    public int Rating { get; set; }

    [BsonElement("comment")]
    public string? Comment { get; set; }

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; }
}
