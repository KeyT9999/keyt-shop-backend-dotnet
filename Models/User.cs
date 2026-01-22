using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace KeytShop.Backend.WebApi.Models;

[BsonIgnoreExtraElements]
public class User
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("username")]
    public string Username { get; set; } = string.Empty;

    [BsonElement("email")]
    public string Email { get; set; } = string.Empty;

    [BsonElement("password")]
    public string? Password { get; set; }

    [BsonElement("loginType")]
    public string LoginType { get; set; } = "login-common"; // login-common, login-google

    [BsonElement("googleId")]
    public string? GoogleId { get; set; }

    [BsonElement("admin")]
    public bool IsAdmin { get; set; } = false;

    [BsonElement("phone")]
    public string? Phone { get; set; }

    [BsonElement("displayName")]
    public string? DisplayName { get; set; }

    [BsonElement("avatar")]
    public string? Avatar { get; set; }

    [BsonElement("address")]
    public UserAddress? Address { get; set; }

    [BsonElement("settings")]
    public UserSettings? Settings { get; set; }

    [BsonElement("emailVerified")]
    public bool EmailVerified { get; set; } = false;

    [BsonElement("emailVerificationToken")]
    public string? EmailVerificationToken { get; set; }

    [BsonElement("emailVerificationExpires")]
    public DateTime? EmailVerificationExpires { get; set; }

    [BsonElement("passwordResetToken")]
    public string? PasswordResetToken { get; set; }

    [BsonElement("passwordResetExpires")]
    public DateTime? PasswordResetExpires { get; set; }

    [BsonElement("geminiApiKey")]
    public string? GeminiApiKey { get; set; }

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; }

    [BsonElement("updatedAt")]
    public DateTime UpdatedAt { get; set; }
}

[BsonIgnoreExtraElements]
public class UserAddress
{
    [BsonElement("street")]
    public string? Street { get; set; }

    [BsonElement("city")]
    public string? City { get; set; }

    [BsonElement("country")]
    public string? Country { get; set; }
}

[BsonIgnoreExtraElements]
public class UserSettings
{
    [BsonElement("notifications")]
    public NotificationSettings? Notifications { get; set; }

    [BsonElement("theme")]
    public string Theme { get; set; } = "dark";

    [BsonElement("language")]
    public string Language { get; set; } = "vi";
}

[BsonIgnoreExtraElements]
public class NotificationSettings
{
    [BsonElement("email")]
    public bool Email { get; set; } = true;

    [BsonElement("promotions")]
    public bool Promotions { get; set; } = true;
}
