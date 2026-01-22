using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace KeytShop.Backend.WebApi.Models;

[BsonIgnoreExtraElements]
public class ChatGptAccount
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("chatgptEmail")]
    public string ChatgptEmail { get; set; } = string.Empty;

    [BsonElement("secretKey")]
    public string SecretKey { get; set; } = string.Empty;

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; }

    [BsonElement("updatedAt")]
    public DateTime UpdatedAt { get; set; }
}
