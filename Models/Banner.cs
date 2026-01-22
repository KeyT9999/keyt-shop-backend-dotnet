using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace KeytShop.Backend.WebApi.Models;

[BsonIgnoreExtraElements]
public class Banner
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("title")]
    public string? Title { get; set; }

    [BsonElement("description")]
    public string? Description { get; set; }

    [BsonElement("imageUrl")]
    public string? ImageUrl { get; set; }

    [BsonElement("youtubeUrl")]
    public string? YoutubeUrl { get; set; }

    [BsonElement("link")]
    public string? Link { get; set; }

    [BsonElement("position")]
    public string Position { get; set; } = "hero"; // hero, flash_sale, promo, footer

    [BsonElement("order")]
    public int Order { get; set; } = 0;

    [BsonElement("isActive")]
    public bool IsActive { get; set; } = true;

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; }

    [BsonElement("updatedAt")]
    public DateTime UpdatedAt { get; set; }
}
