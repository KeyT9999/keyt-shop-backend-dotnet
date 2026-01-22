using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using MongoDB.Driver;

namespace KeytShop.Backend.WebApi.Services;

public interface IOrderEmailSchedulerService
{
    Task<SchedulerResult> CheckAndSendPaymentRemindersAsync();
    Task<SchedulerResult> CheckAndSendPendingOrderRemindersAsync();
    Task<SchedulerResult> AutoCancelUnpaidOrdersAsync();
    Task<DailySummaryResult> SendDailyOrderSummaryAsync();
}

public class OrderEmailSchedulerService : IOrderEmailSchedulerService
{
    private readonly MongoDbService _mongoService;
    private readonly IEmailService _emailService;
    private readonly ILogger<OrderEmailSchedulerService> _logger;

    public OrderEmailSchedulerService(
        MongoDbService mongoService,
        IEmailService emailService,
        ILogger<OrderEmailSchedulerService> logger)
    {
        _mongoService = mongoService;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<SchedulerResult> CheckAndSendPaymentRemindersAsync()
    {
        try
        {
            var twoHoursAgo = DateTime.UtcNow.AddHours(-2);

            var orders = await _mongoService.Orders
                .Find(o => o.OrderStatus == "pending" &&
                          o.PaymentStatus == "pending" &&
                          o.CreatedAt <= twoHoursAgo &&
                          o.PaymentReminderSentAt == null)
                .ToListAsync();

            _logger.LogInformation("Found {Count} orders needing payment reminders", orders.Count);

            int sentCount = 0;
            foreach (var order in orders)
            {
                try
                {
                    await _emailService.SendPaymentReminderEmailToUserAsync(order);
                    order.PaymentReminderSentAt = DateTime.UtcNow;
                    order.UpdatedAt = DateTime.UtcNow;
                    await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);
                    _logger.LogInformation("Payment reminder sent for order {OrderId}", order.Id);
                    sentCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to send payment reminder for order {OrderId}", order.Id);
                }
            }

            return new SchedulerResult { Success = true, Count = sentCount };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking payment reminders");
            return new SchedulerResult { Success = false, Error = ex.Message };
        }
    }

    public async Task<SchedulerResult> CheckAndSendPendingOrderRemindersAsync()
    {
        try
        {
            var twentyFourHoursAgo = DateTime.UtcNow.AddHours(-24);

            var orders = await _mongoService.Orders
                .Find(o => o.OrderStatus == "pending" &&
                          (o.PaymentStatus == "paid" || o.PaymentStatus == null) &&
                          o.CreatedAt <= twentyFourHoursAgo)
                .ToListAsync();

            _logger.LogInformation("Found {Count} orders pending confirmation for more than 24 hours", orders.Count);

            foreach (var order in orders)
            {
                try
                {
                    var hoursPending = (int)(DateTime.UtcNow - order.CreatedAt).TotalHours;
                    await _emailService.SendOrderPendingReminderEmailToAdminAsync(order, hoursPending);
                    _logger.LogInformation("Pending order reminder sent for order {OrderId}", order.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to send pending order reminder for order {OrderId}", order.Id);
                }
            }

            return new SchedulerResult { Success = true, Count = orders.Count };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking pending order reminders");
            return new SchedulerResult { Success = false, Error = ex.Message };
        }
    }

    public async Task<SchedulerResult> AutoCancelUnpaidOrdersAsync()
    {
        try
        {
            var sixHoursAgo = DateTime.UtcNow.AddHours(-6);

            var orders = await _mongoService.Orders
                .Find(o => o.OrderStatus == "pending" &&
                          o.PaymentStatus == "pending" &&
                          o.CreatedAt <= sixHoursAgo)
                .ToListAsync();

            _logger.LogInformation("Found {Count} unpaid orders to auto-cancel (older than 6 hours)", orders.Count);

            int cancelledCount = 0;
            foreach (var order in orders)
            {
                try
                {
                    order.OrderStatus = "cancelled";
                    order.UpdatedAt = DateTime.UtcNow;
                    await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);

                    var reason = "Đơn hàng đã tự động hủy do quá thời gian thanh toán (6 giờ)";
                    try
                    {
                        await _emailService.SendOrderCancelledEmailToUserAsync(order, reason);
                        _logger.LogInformation("Cancellation email sent for order {OrderId}", order.Id);
                    }
                    catch (Exception emailEx)
                    {
                        _logger.LogWarning(emailEx, "Failed to send cancellation email for order {OrderId}", order.Id);
                    }

                    _logger.LogInformation("Auto-cancelled order {OrderId} (order code: #{OrderCode})", order.Id, order.OrderCode);
                    cancelledCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to auto-cancel order {OrderId}", order.Id);
                }
            }

            return new SchedulerResult { Success = true, Count = cancelledCount };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error auto-cancelling unpaid orders");
            return new SchedulerResult { Success = false, Error = ex.Message };
        }
    }

    public async Task<DailySummaryResult> SendDailyOrderSummaryAsync()
    {
        try
        {
            var now = DateTime.UtcNow;
            var startOfToday = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc);
            var endOfToday = startOfToday.AddDays(1).AddTicks(-1);

            // Calculate today's orders
            var todayOrders = await _mongoService.Orders
                .CountDocumentsAsync(o => o.CreatedAt >= startOfToday && o.CreatedAt <= endOfToday);

            // Count pending confirmation orders
            var pendingConfirmation = await _mongoService.Orders
                .CountDocumentsAsync(o => o.OrderStatus == "pending");

            // Count processing orders
            var processing = await _mongoService.Orders
                .CountDocumentsAsync(o => o.OrderStatus == "processing");

            // Calculate today's revenue (only paid orders)
            var todayRevenueOrders = await _mongoService.Orders
                .Find(o => o.CreatedAt >= startOfToday && o.CreatedAt <= endOfToday &&
                          (o.PaymentStatus == "paid" || o.PaymentStatus == null))
                .ToListAsync();
            var todayRevenue = todayRevenueOrders.Sum(o => (double)(o.TotalAmount));

            var stats = new DailyOrderStats
            {
                TodayOrders = (int)todayOrders,
                PendingConfirmation = (int)pendingConfirmation,
                Processing = (int)processing,
                TodayRevenue = (decimal)todayRevenue
            };

            // Find orders needing attention
            var twentyFourHoursAgo = DateTime.UtcNow.AddHours(-24);
            var ordersNeedingAttention = await _mongoService.Orders
                .Find(o => (o.OrderStatus == "pending" &&
                           (o.PaymentStatus == "paid" || o.PaymentStatus == null) &&
                           o.CreatedAt <= twentyFourHoursAgo) ||
                          (!string.IsNullOrEmpty(o.Note)) ||
                          (o.Items != null && o.Items.Any(item => item.RequiredFieldsData != null && item.RequiredFieldsData.Count > 0)))
                .SortByDescending(o => o.CreatedAt)
                .Limit(10)
                .ToListAsync();

            _logger.LogInformation("Sending daily order summary: {TodayOrders} orders today, {PendingConfirmation} pending, {Processing} processing, {TodayRevenue} VND revenue",
                stats.TodayOrders, stats.PendingConfirmation, stats.Processing, stats.TodayRevenue);

            await _emailService.SendDailyOrderSummaryEmailToAdminAsync(stats, ordersNeedingAttention);
            _logger.LogInformation("Daily order summary sent to admin");

            return new DailySummaryResult
            {
                Success = true,
                Stats = stats,
                OrdersCount = ordersNeedingAttention.Count
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending daily order summary");
            return new DailySummaryResult { Success = false, Error = ex.Message };
        }
    }
}

public class SchedulerResult
{
    public bool Success { get; set; }
    public int Count { get; set; }
    public string? Error { get; set; }
}

public class DailySummaryResult
{
    public bool Success { get; set; }
    public DailyOrderStats? Stats { get; set; }
    public int OrdersCount { get; set; }
    public string? Error { get; set; }
}

public class DailyOrderStats
{
    public int TodayOrders { get; set; }
    public int PendingConfirmation { get; set; }
    public int Processing { get; set; }
    public decimal TodayRevenue { get; set; }
}
