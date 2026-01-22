using KeytShop.Backend.WebApi.Services;
using Microsoft.Extensions.Hosting;

namespace KeytShop.Backend.WebApi.BackgroundServices;

public class SubscriptionSchedulerService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SubscriptionSchedulerService> _logger;
    private readonly TimeZoneInfo _timeZone;

    public SubscriptionSchedulerService(
        IServiceProvider serviceProvider,
        ILogger<SubscriptionSchedulerService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        // Use Asia/Ho_Chi_Minh timezone
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time") 
            ?? TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")
            ?? TimeZoneInfo.Utc;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("🚀 Subscription Scheduler Service started.");

        // Wait until 08:00 on first run
        await WaitUntilNextScheduledTime(8, 0, stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone);
                var currentTime = now.TimeOfDay;

                // 08:00 - Notify customers ending tomorrow
                if (currentTime.Hours == 8 && currentTime.Minutes == 0)
                {
                    await NotifyCustomersEndingTomorrowAsync();
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); // Wait 1 minute before next check
                }
                // 08:05 - Send admin digest for today
                else if (currentTime.Hours == 8 && currentTime.Minutes == 5)
                {
                    await SendAdminDigestForTodayAsync();
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                }
                // 08:10 - Notify customers expired today
                else if (currentTime.Hours == 8 && currentTime.Minutes == 10)
                {
                    await NotifyCustomersExpiredTodayAsync();
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                }
                else
                {
                    // Check every minute
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in Subscription Scheduler Service loop");
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
        }
    }

    private async Task WaitUntilNextScheduledTime(int hour, int minute, CancellationToken stoppingToken)
    {
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone);
        var targetTime = new DateTime(now.Year, now.Month, now.Day, hour, minute, 0);
        
        if (targetTime <= now)
        {
            targetTime = targetTime.AddDays(1);
        }

        var delay = targetTime - now;
        if (delay.TotalMilliseconds > 0)
        {
            _logger.LogInformation("⏰ Waiting until {TargetTime} ({Delay} from now) to start subscription scheduler", targetTime, delay);
            await Task.Delay(delay, stoppingToken);
        }
    }

    private async Task NotifyCustomersEndingTomorrowAsync()
    {
        _logger.LogInformation("🕐 Running scheduled job: notifyCustomersEndingTomorrow");
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var subscriptionService = scope.ServiceProvider.GetRequiredService<ISubscriptionService>();

            var notified = await subscriptionService.NotifyCustomersEndingTomorrowAsync();
            _logger.LogInformation("✅ Notified {Count} customers about subscriptions ending tomorrow", notified);
        }
        catch (Exception err)
        {
            _logger.LogError(err, "❌ Error in notifyCustomersEndingTomorrow");
        }
    }

    private async Task SendAdminDigestForTodayAsync()
    {
        _logger.LogInformation("🕐 Running scheduled job: sendAdminDigestForToday");
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var subscriptionService = scope.ServiceProvider.GetRequiredService<ISubscriptionService>();

            var count = await subscriptionService.SendAdminDigestForTodayAsync();
            _logger.LogInformation("✅ Sent admin digest for {Count} subscriptions ending today", count);
        }
        catch (Exception err)
        {
            _logger.LogError(err, "❌ Error in sendAdminDigestForToday");
        }
    }

    private async Task NotifyCustomersExpiredTodayAsync()
    {
        _logger.LogInformation("🕐 Running scheduled job: notifyCustomersExpiredToday");
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var subscriptionService = scope.ServiceProvider.GetRequiredService<ISubscriptionService>();

            var notified = await subscriptionService.NotifyCustomersExpiredTodayAsync();
            _logger.LogInformation("✅ Notified {Count} customers about expired subscriptions", notified);
        }
        catch (Exception err)
        {
            _logger.LogError(err, "❌ Error in notifyCustomersExpiredToday");
        }
    }
}
