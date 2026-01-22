using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using KeytShop.Backend.WebApi.Utils;
using MongoDB.Driver;

namespace KeytShop.Backend.WebApi.Services;

public interface IChatGptAccountService
{
    Task<ChatGptAccount> SaveChatGptAccountAsync(ChatGptAccountData data);
    Task<ChatGptAccount?> FindByEmailAsync(string chatgptEmail);
    Task<bool> ExistsByEmailAsync(string chatgptEmail);
    Task<List<ChatGptAccount>> GetAllChatGptAccountsAsync();
    Task<ChatGptAccount?> GetChatGptAccountByIdAsync(string id);
    Task<ChatGptAccount?> UpdateChatGptAccountAsync(string id, ChatGptAccountData updateData);
    Task<bool> DeleteChatGptAccountAsync(string id);
    string GenerateOtp(string secretKey);
}

public class ChatGptAccountService : IChatGptAccountService
{
    private readonly MongoDbService _mongoService;
    private readonly ILogger<ChatGptAccountService> _logger;

    public ChatGptAccountService(
        MongoDbService mongoService,
        ILogger<ChatGptAccountService> logger)
    {
        _mongoService = mongoService;
        _logger = logger;
    }

    public async Task<ChatGptAccount> SaveChatGptAccountAsync(ChatGptAccountData data)
    {
        var account = new ChatGptAccount
        {
            ChatgptEmail = data.ChatgptEmail?.Trim().ToLower() ?? string.Empty,
            SecretKey = data.SecretKey?.Trim() ?? string.Empty,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _mongoService.ChatGptAccounts.InsertOneAsync(account);
        return account;
    }

    public async Task<ChatGptAccount?> FindByEmailAsync(string chatgptEmail)
    {
        if (string.IsNullOrEmpty(chatgptEmail)) return null;
        var normalized = chatgptEmail.Trim().ToLower();
        return await _mongoService.ChatGptAccounts
            .Find(a => a.ChatgptEmail == normalized)
            .FirstOrDefaultAsync();
    }

    public async Task<bool> ExistsByEmailAsync(string chatgptEmail)
    {
        if (string.IsNullOrEmpty(chatgptEmail)) return false;
        var normalized = chatgptEmail.Trim().ToLower();
        return await _mongoService.ChatGptAccounts
            .Find(a => a.ChatgptEmail == normalized)
            .AnyAsync();
    }

    public async Task<List<ChatGptAccount>> GetAllChatGptAccountsAsync()
    {
        return await _mongoService.ChatGptAccounts
            .Find(_ => true)
            .SortByDescending(a => a.CreatedAt)
            .ToListAsync();
    }

    public async Task<ChatGptAccount?> GetChatGptAccountByIdAsync(string id)
    {
        return await _mongoService.ChatGptAccounts
            .Find(a => a.Id == id)
            .FirstOrDefaultAsync();
    }

    public async Task<ChatGptAccount?> UpdateChatGptAccountAsync(string id, ChatGptAccountData updateData)
    {
        var account = await GetChatGptAccountByIdAsync(id);
        if (account == null) return null;

        if (!string.IsNullOrEmpty(updateData.ChatgptEmail))
        {
            var normalized = updateData.ChatgptEmail.Trim().ToLower();
            // Check if email already exists for another account
            var existing = await _mongoService.ChatGptAccounts
                .Find(a => a.ChatgptEmail == normalized && a.Id != id)
                .FirstOrDefaultAsync();
            if (existing != null)
            {
                throw new Exception("Email ChatGPT đã tồn tại.");
            }
            account.ChatgptEmail = normalized;
        }

        if (!string.IsNullOrEmpty(updateData.SecretKey))
        {
            account.SecretKey = updateData.SecretKey.Trim();
        }

        account.UpdatedAt = DateTime.UtcNow;
        await _mongoService.ChatGptAccounts.ReplaceOneAsync(a => a.Id == id, account);
        return account;
    }

    public async Task<bool> DeleteChatGptAccountAsync(string id)
    {
        var result = await _mongoService.ChatGptAccounts.DeleteOneAsync(a => a.Id == id);
        return result.DeletedCount > 0;
    }

    public string GenerateOtp(string secretKey)
    {
        return TotpUtil.GetTotpCode(secretKey);
    }
}

public class ChatGptAccountData
{
    public string ChatgptEmail { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
}
