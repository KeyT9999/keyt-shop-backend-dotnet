using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace KeytShop.Backend.WebApi.Models;

[BsonIgnoreExtraElements]
public class PriceChangeLog
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("productId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string ProductId { get; set; } = string.Empty;

    [BsonElement("oldPrice")]
    public decimal OldPrice { get; set; }

    [BsonElement("newPrice")]
    public decimal NewPrice { get; set; }

    [BsonElement("currency")]
    public string Currency { get; set; } = "VND";

    [BsonElement("changedBy")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? ChangedBy { get; set; }

    [BsonElement("reason")]
    public string Reason { get; set; } = "update_product";

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
