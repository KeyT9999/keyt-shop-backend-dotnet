using KeytShop.Backend.WebApi.Services;
using Microsoft.Extensions.Hosting;

namespace KeytShop.Backend.WebApi.BackgroundServices;

public class OrderMonitorService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OrderMonitorService> _logger;
    private readonly TimeZoneInfo _timeZone;
    private DateTime _lastHourlyCheck = DateTime.MinValue;
    private DateTime _lastSixHourCheck = DateTime.MinValue;
    private DateTime _lastDailyCheck = DateTime.MinValue;

    public OrderMonitorService(
        IServiceProvider serviceProvider,
        ILogger<OrderMonitorService> logger)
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
        _logger.LogInformation("🚀 Order Monitor Service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = DateTime.UtcNow;
                var localNow = TimeZoneInfo.ConvertTimeFromUtc(now, _timeZone);

                // Every hour - Payment reminders and auto-cancel
                if ((now - _lastHourlyCheck).TotalHours >= 1)
                {
                    await CheckAndSendPaymentRemindersAsync();
                    await AutoCancelUnpaidOrdersAsync();
                    _lastHourlyCheck = now;
                }

                // Every 6 hours - Pending order reminders
                if ((now - _lastSixHourCheck).TotalHours >= 6)
                {
                    await CheckAndSendPendingOrderRemindersAsync();
                    _lastSixHourCheck = now;
                }

                // Daily at 20:00 - Daily order summary
                if (localNow.Hour == 20 && localNow.Minute == 0 && (now - _lastDailyCheck).TotalDays >= 1)
                {
                    await SendDailyOrderSummaryAsync();
                    _lastDailyCheck = now;
                }

                // Check every minute
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error in Order Monitor Service loop");
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
        }
    }

    private async Task CheckAndSendPaymentRemindersAsync()
    {
        _logger.LogInformation("🕐 Running scheduled job: checkAndSendPaymentReminders");
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var schedulerService = scope.ServiceProvider.GetRequiredService<IOrderEmailSchedulerService>();

            var result = await schedulerService.CheckAndSendPaymentRemindersAsync();
            _logger.LogInformation("✅ Payment reminders sent: {Count} orders", result.Count);
        }
        catch (Exception err)
        {
            _logger.LogError(err, "❌ Error in checkAndSendPaymentReminders");
        }
    }

    private async Task AutoCancelUnpaidOrdersAsync()
    {
        _logger.LogInformation("🕐 Running scheduled job: autoCancelUnpaidOrders");
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var schedulerService = scope.ServiceProvider.GetRequiredService<IOrderEmailSchedulerService>();

            var result = await schedulerService.AutoCancelUnpaidOrdersAsync();
            _logger.LogInformation("✅ Auto-cancelled unpaid orders: {Count} orders", result.Count);
        }
        catch (Exception err)
        {
            _logger.LogError(err, "❌ Error in autoCancelUnpaidOrders");
        }
    }

    private async Task CheckAndSendPendingOrderRemindersAsync()
    {
        _logger.LogInformation("🕐 Running scheduled job: checkAndSendPendingOrderReminders");
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var schedulerService = scope.ServiceProvider.GetRequiredService<IOrderEmailSchedulerService>();

            var result = await schedulerService.CheckAndSendPendingOrderRemindersAsync();
            _logger.LogInformation("✅ Pending order reminders sent: {Count} orders", result.Count);
        }
        catch (Exception err)
        {
            _logger.LogError(err, "❌ Error in checkAndSendPendingOrderReminders");
        }
    }

    private async Task SendDailyOrderSummaryAsync()
    {
        _logger.LogInformation("🕐 Running scheduled job: sendDailyOrderSummary");
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var schedulerService = scope.ServiceProvider.GetRequiredService<IOrderEmailSchedulerService>();

            var result = await schedulerService.SendDailyOrderSummaryAsync();
            _logger.LogInformation("✅ Daily order summary sent: {TodayOrders} orders today", result.Stats?.TodayOrders ?? 0);
        }
        catch (Exception err)
        {
            _logger.LogError(err, "❌ Error in sendDailyOrderSummary");
        }
    }
}
