using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Settings;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace KeytShop.Backend.WebApi.Services;

public class MongoDbService
{
    private readonly IMongoDatabase _database;

    public MongoDbService(IOptions<DatabaseSettings> databaseSettings)
    {
        var mongoClient = new MongoClient(databaseSettings.Value.ConnectionString);
        _database = mongoClient.GetDatabase(databaseSettings.Value.DatabaseName);
    }

    public IMongoCollection<User> Users => _database.GetCollection<User>("users");
    public IMongoCollection<Product> Products => _database.GetCollection<Product>("products");
    public IMongoCollection<Order> Orders => _database.GetCollection<Order>("orders");
    public IMongoCollection<PriceChangeLog> PriceChangeLogs => _database.GetCollection<PriceChangeLog>("priceChangeLogs");
    public IMongoCollection<Banner> Banners => _database.GetCollection<Banner>("banners");
    public IMongoCollection<Category> Categories => _database.GetCollection<Category>("categories");
    public IMongoCollection<ChatGptAccount> ChatGptAccounts => _database.GetCollection<ChatGptAccount>("chatgptAccounts");
    public IMongoCollection<OtpRequest> OtpRequests => _database.GetCollection<OtpRequest>("otpRequests");
    public IMongoCollection<Review> Reviews => _database.GetCollection<Review>("reviews");
    public IMongoCollection<ServiceSubscription> ServiceSubscriptions => _database.GetCollection<ServiceSubscription>("serviceSubscriptions");
    public IMongoCollection<UserLoginHistory> UserLoginHistories => _database.GetCollection<UserLoginHistory>("userLoginHistories");
}
