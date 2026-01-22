using KeytShop.Backend.WebApi.Models;

namespace KeytShop.Backend.WebApi.Services;

public interface IEmailService
{
    Task SendEmailAsync(string to, string subject, string htmlContent);
    Task SendVerificationEmailAsync(string to, string name, string token);
    Task SendPasswordResetEmailAsync(string to, string name, string token);
    Task SendOrderConfirmationEmailAsync(string to, string name, object orderDetails);
    Task SendOrderSuccessEmailAsync(string to, string name, object orderDetails);
    Task SendOrderStatusEmailAsync(string to, string name, string orderCode, string status, string note);
    Task SendPaymentReminderEmailAsync(string to, string name, object orderDetails);
    Task SendLowStockAlertAsync(string productName, int currentStock);
    
    // New methods
    Task SendWelcomeEmailAsync(string to, string username);
    Task SendPaymentSuccessEmailToUserAsync(Order order);
    Task SendPaymentExpiredEmailToUserAsync(Order order);
    Task SendPaymentFailedEmailToUserAsync(Order order, string reason);
    Task SendOrderNewAndPaidEmailToAdminAsync(Order order);
    Task SendOrderCompletedEmailToUserAsync(Order order, string? completionInstructions = null);
    Task SendOrderCancelledEmailToUserAsync(Order order, string reason);
    Task SendOrderPendingReminderEmailToAdminAsync(Order order, int hoursPending);
    Task SendDailyOrderSummaryEmailToAdminAsync(DailyOrderStats stats, List<Order> ordersNeedingAttention);
    Task SendSubscriptionExpiryReminderToCustomerAsync(string toEmail, string serviceName, DateTime endDate);
    Task SendSubscriptionExpiredToCustomerAsync(string toEmail, string serviceName, DateTime endDate);
    Task SendSubscriptionExpiryDigestToAdminAsync(List<ServiceSubscription> subscriptions);
    Task SendSubscriptionExpiryTodayDigestToAdminAsync(List<ServiceSubscription> subscriptions);
    Task SendPaymentReminderEmailToUserAsync(Order order);
    string GetAdminEmail();
}
