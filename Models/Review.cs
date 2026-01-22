using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace KeytShop.Backend.WebApi.Models;

[BsonIgnoreExtraElements]
public class Review
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("userId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string UserId { get; set; } = string.Empty;

    [BsonElement("productId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string ProductId { get; set; } = string.Empty;

    [BsonElement("orderId")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string OrderId { get; set; } = string.Empty;

    [BsonElement("rating")]
    public int Rating { get; set; }

    [BsonElement("comment")]
    public string Comment { get; set; } = string.Empty;

    [BsonElement("images")]
    public List<string> Images { get; set; } = new();

    [BsonElement("reply")]
    public ReviewReply? Reply { get; set; }

    [BsonElement("status")]
    public string Status { get; set; } = "active"; // active, hidden, reported

    [BsonElement("likes")]
    public int Likes { get; set; } = 0;

    [BsonElement("verified")]
    public bool Verified { get; set; } = true;

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; }

    [BsonElement("updatedAt")]
    public DateTime UpdatedAt { get; set; }
}

[BsonIgnoreExtraElements]
public class ReviewReply
{
    [BsonElement("content")]
    public string? Content { get; set; }

    [BsonElement("repliedAt")]
    public DateTime? RepliedAt { get; set; }

    [BsonElement("repliedBy")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? RepliedBy { get; set; }
}
