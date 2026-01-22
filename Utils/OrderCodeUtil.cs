using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using MongoDB.Driver;

namespace KeytShop.Backend.WebApi.Utils;

public class OrderCodeUtil
{
    private readonly MongoDbService _mongoService;
    private const int MaxRetries = 10;
    private const int MinOrderCode = 100000;
    private const int MaxOrderCode = 999999;

    public OrderCodeUtil(MongoDbService mongoService)
    {
        _mongoService = mongoService;
    }

    /// <summary>
    /// Generate unique 6-digit order code (100000-999999)
    /// </summary>
    /// <returns>Unique order code</returns>
    public async Task<long> GenerateUniqueOrderCodeAsync()
    {
        int attempts = 0;
        Random random = new Random();

        while (attempts < MaxRetries)
        {
            // Generate random number from 100000 to 999999
            long orderCode = random.Next(MinOrderCode, MaxOrderCode + 1);

            // Check if this code already exists
            var existingOrder = await _mongoService.Orders
                .Find(o => o.OrderCode == orderCode)
                .FirstOrDefaultAsync();

            if (existingOrder == null)
            {
                return orderCode;
            }

            attempts++;
            // Log warning (can use ILogger if needed)
        }

        // If after MAX_RETRIES attempts still duplicate, throw error
        throw new Exception("Không thể tạo mã đơn hàng duy nhất sau nhiều lần thử. Vui lòng thử lại.");
    }
}
