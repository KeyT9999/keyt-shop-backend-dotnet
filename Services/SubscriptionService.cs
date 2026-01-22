using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using KeytShop.Backend.WebApi.Utils;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace KeytShop.Backend.WebApi.Services;

public interface ISubscriptionService
{
    Task<ServiceSubscription> SaveAsync(SubscriptionData data);
    Task<bool> DeleteByIdAsync(string id);
    Task<ServiceSubscription?> FindByIdAsync(string id);
    Task<List<ServiceSubscription>> FindAllAsync();
    Task<List<ServiceSubscription>> SearchAsync(string? q, string? status, string? before);
    Task<List<ServiceSubscription>> FindEndingTomorrowAsync();
    Task<List<ServiceSubscription>> FindEndingTodayAsync();
    Task<List<ServiceSubscription>> FindEndingTomorrowAndNotNotifiedAsync();
    Task<int> NotifyCustomersEndingTomorrowAsync();
    Task<int> SendAdminDigestForTodayAsync();
    Task<List<ServiceSubscription>> FindEndingTodayAndNotExpiredNotifiedAsync();
    Task<int> NotifyCustomersExpiredTodayAsync();
    Task<bool> SendReminderNowAsync(string subscriptionId);
    Task<ImportResult> ImportFromTextAsync(string rawText);
}

public class SubscriptionService : ISubscriptionService
{
    private readonly MongoDbService _mongoService;
    private readonly IEmailService _emailService;
    private readonly ILogger<SubscriptionService> _logger;

    public SubscriptionService(
        MongoDbService mongoService,
        IEmailService emailService,
        ILogger<SubscriptionService> logger)
    {
        _mongoService = mongoService;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<ServiceSubscription> SaveAsync(SubscriptionData data)
    {
        var subscription = new ServiceSubscription
        {
            CustomerEmail = data.CustomerEmail?.Trim().ToLower() ?? string.Empty,
            ContactZalo = data.ContactZalo?.Trim() ?? null,
            ContactInstagram = data.ContactInstagram?.Trim() ?? null,
            ServiceName = data.ServiceName?.Trim() ?? string.Empty,
            StartDate = data.StartDate,
            EndDate = data.EndDate,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _mongoService.ServiceSubscriptions.InsertOneAsync(subscription);
        return subscription;
    }

    public async Task<bool> DeleteByIdAsync(string id)
    {
        var result = await _mongoService.ServiceSubscriptions.DeleteOneAsync(s => s.Id == id);
        return result.DeletedCount > 0;
    }

    public async Task<ServiceSubscription?> FindByIdAsync(string id)
    {
        return await _mongoService.ServiceSubscriptions.Find(s => s.Id == id).FirstOrDefaultAsync();
    }

    public async Task<List<ServiceSubscription>> FindAllAsync()
    {
        return await _mongoService.ServiceSubscriptions
            .Find(_ => true)
            .SortBy(s => s.EndDate)
            .ToListAsync();
    }

    public async Task<List<ServiceSubscription>> SearchAsync(string? q, string? status, string? before)
    {
        var filterBuilder = Builders<ServiceSubscription>.Filter;
        var filters = new List<FilterDefinition<ServiceSubscription>>();

        // Text search
        if (!string.IsNullOrWhiteSpace(q))
        {
            var searchRegex = new BsonRegularExpression(q.Trim(), "i");
            filters.Add(filterBuilder.Or(
                filterBuilder.Regex(s => s.CustomerEmail, searchRegex),
                filterBuilder.Regex(s => s.ServiceName, searchRegex),
                filterBuilder.Regex(s => s.ContactZalo ?? "", searchRegex),
                filterBuilder.Regex(s => s.ContactInstagram ?? "", searchRegex)
            ));
        }

        // Status filter
        if (!string.IsNullOrWhiteSpace(status))
        {
            var now = DateTime.UtcNow;
            switch (status.ToLower())
            {
                case "active":
                    filters.Add(filterBuilder.Gte(s => s.EndDate, now));
                    break;
                case "expired":
                    filters.Add(filterBuilder.Lt(s => s.EndDate, now));
                    break;
                case "notified":
                    filters.Add(filterBuilder.Eq(s => s.PreExpiryNotified, true));
                    break;
                case "pending":
                    filters.Add(filterBuilder.Eq(s => s.PreExpiryNotified, false));
                    break;
            }
        }

        // Before date filter
        if (!string.IsNullOrWhiteSpace(before))
        {
            try
            {
                var beforeDate = DateUtil.ParseFlexibleDate(before);
                filters.Add(filterBuilder.Lte(s => s.EndDate, beforeDate));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Invalid before date: {Before}", before);
            }
        }

        var filter = filters.Count > 0 ? filterBuilder.And(filters) : filterBuilder.Empty;
        return await _mongoService.ServiceSubscriptions
            .Find(filter)
            .SortBy(s => s.EndDate)
            .ToListAsync();
    }

    public async Task<List<ServiceSubscription>> FindEndingTomorrowAsync()
    {
        var tomorrow = DateTime.UtcNow.Date.AddDays(1);
        var tomorrowEnd = tomorrow.AddDays(1).AddTicks(-1);

        return await _mongoService.ServiceSubscriptions
            .Find(s => s.EndDate >= tomorrow && s.EndDate <= tomorrowEnd)
            .ToListAsync();
    }

    public async Task<List<ServiceSubscription>> FindEndingTodayAsync()
    {
        var today = DateTime.UtcNow.Date;
        var todayEnd = today.AddDays(1).AddTicks(-1);

        return await _mongoService.ServiceSubscriptions
            .Find(s => s.EndDate >= today && s.EndDate <= todayEnd)
            .ToListAsync();
    }

    public async Task<List<ServiceSubscription>> FindEndingTomorrowAndNotNotifiedAsync()
    {
        var tomorrow = DateTime.UtcNow.Date.AddDays(1);
        var tomorrowEnd = tomorrow.AddDays(1).AddTicks(-1);

        return await _mongoService.ServiceSubscriptions
            .Find(s => s.EndDate >= tomorrow && s.EndDate <= tomorrowEnd && !s.PreExpiryNotified)
            .ToListAsync();
    }

    public async Task<int> NotifyCustomersEndingTomorrowAsync()
    {
        var due = await FindEndingTomorrowAndNotNotifiedAsync();
        if (due.Count == 0) return 0;

        int notified = 0;
        foreach (var subscription in due)
        {
            try
            {
                await _emailService.SendSubscriptionExpiryReminderToCustomerAsync(
                    subscription.CustomerEmail,
                    subscription.ServiceName,
                    subscription.EndDate
                );
                subscription.PreExpiryNotified = true;
                subscription.ManualReminderSentAt = DateTime.UtcNow;
                subscription.UpdatedAt = DateTime.UtcNow;
                await _mongoService.ServiceSubscriptions.ReplaceOneAsync(s => s.Id == subscription.Id, subscription);
                notified++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to notify {Email}", subscription.CustomerEmail);
            }
        }

        // Send digest to admin
        if (notified > 0)
        {
            await _emailService.SendSubscriptionExpiryDigestToAdminAsync(due);
        }

        return notified;
    }

    public async Task<int> SendAdminDigestForTodayAsync()
    {
        var dueToday = await FindEndingTodayAsync();
        if (dueToday.Count == 0) return 0;

        await _emailService.SendSubscriptionExpiryTodayDigestToAdminAsync(dueToday);
        return dueToday.Count;
    }

    public async Task<List<ServiceSubscription>> FindEndingTodayAndNotExpiredNotifiedAsync()
    {
        var today = DateTime.UtcNow.Date;
        var todayEnd = today.AddDays(1).AddTicks(-1);

        return await _mongoService.ServiceSubscriptions
            .Find(s => s.EndDate >= today && s.EndDate <= todayEnd && !s.ExpiredNotified)
            .ToListAsync();
    }

    public async Task<int> NotifyCustomersExpiredTodayAsync()
    {
        var expired = await FindEndingTodayAndNotExpiredNotifiedAsync();
        if (expired.Count == 0) return 0;

        int notified = 0;
        foreach (var subscription in expired)
        {
            try
            {
                await _emailService.SendSubscriptionExpiredToCustomerAsync(
                    subscription.CustomerEmail,
                    subscription.ServiceName,
                    subscription.EndDate
                );
                subscription.ExpiredNotified = true;
                subscription.UpdatedAt = DateTime.UtcNow;
                await _mongoService.ServiceSubscriptions.ReplaceOneAsync(s => s.Id == subscription.Id, subscription);
                notified++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to notify expired {Email}", subscription.CustomerEmail);
            }
        }

        return notified;
    }

    public async Task<bool> SendReminderNowAsync(string subscriptionId)
    {
        var subscription = await FindByIdAsync(subscriptionId);
        if (subscription == null) return false;

        try
        {
            await _emailService.SendSubscriptionExpiryReminderToCustomerAsync(
                subscription.CustomerEmail,
                subscription.ServiceName,
                subscription.EndDate
            );
            subscription.PreExpiryNotified = true;
            subscription.ManualReminderSentAt = DateTime.UtcNow;
            subscription.UpdatedAt = DateTime.UtcNow;
            await _mongoService.ServiceSubscriptions.ReplaceOneAsync(s => s.Id == subscription.Id, subscription);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send reminder");
            return false;
        }
    }

    public async Task<ImportResult> ImportFromTextAsync(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return new ImportResult { Success = 0, Failed = 0, Errors = new List<string> { "Dữ liệu trống" } };
        }

        var lines = rawText.Replace("\r", "").Split('\n');
        int success = 0;
        int failed = 0;
        var errors = new List<string>();

        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (string.IsNullOrEmpty(line)) continue;

            // Try tab first, then 2+ spaces, then single spaces
            string[] parts;
            if (line.Contains('\t'))
            {
                parts = line.Split('\t');
            }
            else if (Regex.IsMatch(line, @"\s{2,}"))
            {
                parts = Regex.Split(line, @"\s{2,}");
            }
            else
            {
                parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }

            if (parts.Length < 4)
            {
                failed++;
                errors.Add($"Dòng {i + 1}: Không đúng định dạng (cần 4 cột: email, dịch vụ, bắt đầu, kết thúc)");
                continue;
            }

            var email = parts[0].Trim();
            if (string.IsNullOrEmpty(email))
            {
                continue; // Skip rows without email
            }

            var service = parts[1].Trim();
            var startStr = parts[2].Trim();
            var endStr = parts[3].Trim();
            var zalo = parts.Length > 4 ? parts[4].Trim() : null;
            var instagram = parts.Length > 5 ? parts[5].Trim() : null;

            try
            {
                var startDate = DateUtil.ParseFlexibleDate(startStr);
                var endDate = DateUtil.ParseFlexibleDate(endStr);

                await SaveAsync(new SubscriptionData
                {
                    CustomerEmail = email,
                    ServiceName = service,
                    StartDate = startDate,
                    EndDate = endDate,
                    ContactZalo = string.IsNullOrEmpty(zalo) ? null : zalo,
                    ContactInstagram = string.IsNullOrEmpty(instagram) ? null : instagram
                });

                success++;
            }
            catch (Exception ex)
            {
                failed++;
                errors.Add($"Dòng {i + 1}: {ex.Message}");
            }
        }

        return new ImportResult { Success = success, Failed = failed, Errors = errors };
    }
}

public class SubscriptionData
{
    public string CustomerEmail { get; set; } = string.Empty;
    public string? ContactZalo { get; set; }
    public string? ContactInstagram { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

public class ImportResult
{
    public int Success { get; set; }
    public int Failed { get; set; }
    public List<string> Errors { get; set; } = new();
}
