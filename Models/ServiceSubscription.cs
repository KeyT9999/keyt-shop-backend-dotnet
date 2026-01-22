using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace KeytShop.Backend.WebApi.Models;

[BsonIgnoreExtraElements]
public class ServiceSubscription
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("customerEmail")]
    public string CustomerEmail { get; set; } = string.Empty;

    [BsonElement("contactZalo")]
    public string? ContactZalo { get; set; }

    [BsonElement("contactInstagram")]
    public string? ContactInstagram { get; set; }

    [BsonElement("serviceName")]
    public string ServiceName { get; set; } = string.Empty;

    [BsonElement("startDate")]
    public DateTime StartDate { get; set; }

    [BsonElement("endDate")]
    public DateTime EndDate { get; set; }

    [BsonElement("preExpiryNotified")]
    public bool PreExpiryNotified { get; set; } = false;

    [BsonElement("expiredNotified")]
    public bool ExpiredNotified { get; set; } = false;

    [BsonElement("manualReminderSentAt")]
    public DateTime? ManualReminderSentAt { get; set; }

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; }

    [BsonElement("updatedAt")]
    public DateTime UpdatedAt { get; set; }
}
