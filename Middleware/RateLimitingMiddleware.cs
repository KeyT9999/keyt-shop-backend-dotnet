using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace KeytShop.Backend.WebApi.Middleware;

public static class RateLimitingMiddleware
{
    public static IServiceCollection AddCustomRateLimiting(this IServiceCollection services)
    {
        // Register: 5 requests per 15 minutes
        services.AddRateLimiter(options =>
        {
            options.AddFixedWindowLimiter("register", limiterOptions =>
            {
                limiterOptions.PermitLimit = 5;
                limiterOptions.Window = TimeSpan.FromMinutes(15);
                limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                limiterOptions.QueueLimit = 0;
            });

            // Order: 10 requests per 15 minutes
            options.AddFixedWindowLimiter("order", limiterOptions =>
            {
                limiterOptions.PermitLimit = 10;
                limiterOptions.Window = TimeSpan.FromMinutes(15);
                limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                limiterOptions.QueueLimit = 0;
            });

            // Review: 10 requests per 15 minutes
            options.AddFixedWindowLimiter("review", limiterOptions =>
            {
                limiterOptions.PermitLimit = 10;
                limiterOptions.Window = TimeSpan.FromMinutes(15);
                limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                limiterOptions.QueueLimit = 0;
            });

            // Password Reset: 3 requests per hour
            options.AddFixedWindowLimiter("password-reset", limiterOptions =>
            {
                limiterOptions.PermitLimit = 3;
                limiterOptions.Window = TimeSpan.FromHours(1);
                limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                limiterOptions.QueueLimit = 0;
            });

            // Email Verification: 3 requests per hour
            options.AddFixedWindowLimiter("email-verification", limiterOptions =>
            {
                limiterOptions.PermitLimit = 3;
                limiterOptions.Window = TimeSpan.FromHours(1);
                limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                limiterOptions.QueueLimit = 0;
            });

            // Global rejection response
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                // Get policy name from the rejected lease if available
                string? policyName = null;
                if (context.Lease is RateLimitLease lease)
                {
                    // Try to extract policy name from metadata
                    var endpoint = context.HttpContext.GetEndpoint();
                    if (endpoint != null)
                    {
                        // Check route pattern to determine policy
                        var route = endpoint.DisplayName ?? "";
                        if (route.Contains("/auth/register", StringComparison.OrdinalIgnoreCase))
                            policyName = "register";
                        else if (route.Contains("/orders", StringComparison.OrdinalIgnoreCase))
                            policyName = "order";
                        else if (route.Contains("/reviews", StringComparison.OrdinalIgnoreCase))
                            policyName = "review";
                        else if (route.Contains("/auth/reset-password", StringComparison.OrdinalIgnoreCase))
                            policyName = "password-reset";
                        else if (route.Contains("/auth/verify-email", StringComparison.OrdinalIgnoreCase))
                            policyName = "email-verification";
                    }
                }
                var message = GetRateLimitMessage(policyName);
                await context.HttpContext.Response.WriteAsJsonAsync(new { message }, cancellationToken);
            };
        });

        return services;
    }

    private static string GetRateLimitMessage(string? policyName)
    {
        return policyName switch
        {
            "register" => "Quá nhiều lần đăng ký. Vui lòng thử lại sau 15 phút.",
            "order" => "Quá nhiều đơn hàng. Vui lòng thử lại sau 15 phút.",
            "review" => "Quá nhiều đánh giá. Vui lòng thử lại sau 15 phút.",
            "password-reset" => "Quá nhiều lần yêu cầu reset mật khẩu. Vui lòng thử lại sau 1 giờ.",
            "email-verification" => "Quá nhiều lần yêu cầu xác minh email. Vui lòng thử lại sau 1 giờ.",
            _ => "Quá nhiều yêu cầu. Vui lòng thử lại sau."
        };
    }
}
