using KeytShop.Backend.WebApi.Models;

namespace KeytShop.Backend.WebApi.Services;

public interface IUserLoginHistoryService
{
    Task RecordLoginAsync(string userId, string ipAddress, string userAgent);
}

public class UserLoginHistoryService : IUserLoginHistoryService
{
    private readonly MongoDbService _mongoService;

    public UserLoginHistoryService(MongoDbService mongoService)
    {
        _mongoService = mongoService;
    }

    public async Task RecordLoginAsync(string userId, string ipAddress, string userAgent)
    {
        var history = new UserLoginHistory
        {
            UserId = userId,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            LoginTime = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _mongoService.UserLoginHistories.InsertOneAsync(history);
    }
}
