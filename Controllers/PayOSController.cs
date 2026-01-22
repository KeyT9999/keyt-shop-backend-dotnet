using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KeytShop.Backend.WebApi.DTOs;
using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;
using System.Security.Claims;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PayOSController : ControllerBase
{
    private readonly MongoDbService _mongoService;
    private readonly IPayOSService _payOSService;
    private readonly IEmailService _emailService;
    private readonly ISubscriptionService _subscriptionService;
    private readonly ILogger<PayOSController> _logger;
    private readonly IConfiguration _configuration;

    public PayOSController(
        MongoDbService mongoService,
        IPayOSService payOSService,
        IEmailService emailService,
        ISubscriptionService subscriptionService,
        ILogger<PayOSController> logger,
        IConfiguration configuration)
    {
        _mongoService = mongoService;
        _payOSService = payOSService;
        _emailService = emailService;
        _subscriptionService = subscriptionService;
        _logger = logger;
        _configuration = configuration;
    }

    private string GetFrontendUrl() =>
        Environment.GetEnvironmentVariable("FRONTEND_URL") ??
        _configuration["FrontendUrl"] ??
        "https://taphoakeyt.vercel.app";

    // POST: api/payos/create-payment
    [HttpPost("create-payment")]
    [Authorize]
    public async Task<ActionResult> CreatePayment([FromBody] CreatePaymentRequest request)
    {
        try
        {
            if (string.IsNullOrEmpty(request.OrderId))
            {
                return BadRequest(new { message = "Order ID is required" });
            }

            var order = await _mongoService.Orders.Find(o => o.Id == request.OrderId).FirstOrDefaultAsync();
            if (order == null)
            {
                return NotFound(new { message = "Order not found" });
            }

            // Check if user owns this order
            var userId = User.FindFirst("id")?.Value;
            if (order.UserId != null && order.UserId != userId)
            {
                return Forbid();
            }

            // If payment link already exists, return it
            if (!string.IsNullOrEmpty(order.CheckoutUrl) && !string.IsNullOrEmpty(order.PaymentLinkId))
            {
                return Ok(new
                {
                    success = true,
                    checkoutUrl = order.CheckoutUrl,
                    qrCode = order.QrCode,
                    paymentLinkId = order.PaymentLinkId
                });
            }

            // Generate unique PayOS order code
            var payosOrderCode = order.PayosOrderCode ?? long.Parse(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString().Substring(Math.Max(0, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString().Length - 9)) + new Random().Next(100, 1000).ToString());

            // Ensure unique
            while (await _mongoService.Orders.Find(o => o.PayosOrderCode == payosOrderCode).AnyAsync())
            {
                payosOrderCode = long.Parse(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString().Substring(Math.Max(0, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString().Length - 9)) + new Random().Next(100, 1000).ToString());
            }

            var frontendUrl = GetFrontendUrl();
            var returnUrl = Environment.GetEnvironmentVariable("PAYOS_RETURN_URL") ?? $"{frontendUrl}/payment-success";
            var cancelUrl = Environment.GetEnvironmentVariable("PAYOS_CANCEL_URL") ?? $"{frontendUrl}/orders";

            var orderIdShort = order.Id?.Length > 8 ? order.Id.Substring(order.Id.Length - 8) : order.Id ?? "";

            var paymentData = new CreatePaymentLinkRequest
            {
                orderCode = payosOrderCode,
                amount = (int)order.TotalAmount,
                description = $"Don hang {orderIdShort}",
                cancelUrl = cancelUrl,
                returnUrl = returnUrl,
                buyerInfo = new BuyerInfo
                {
                    buyerName = order.Customer.Name,
                    buyerEmail = order.Customer.Email,
                    buyerPhone = order.Customer.Phone
                },
                items = order.Items.Select(i => new ItemData
                {
                    name = i.Name,
                    quantity = i.Quantity,
                    price = (int)i.Price
                }).ToList()
            };

            var result = await _payOSService.CreatePaymentLink(paymentData);

            // Update order with PayOS information
            order.PayosOrderCode = payosOrderCode;
            order.PaymentLinkId = result.data?.paymentLinkId ?? "";
            order.CheckoutUrl = result.data?.checkoutUrl ?? "";
            order.QrCode = result.data?.qrCode ?? "";
            order.UpdatedAt = DateTime.UtcNow;
            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);

            return Ok(new
            {
                success = true,
                checkoutUrl = result.data?.checkoutUrl,
                qrCode = result.data?.qrCode,
                paymentLinkId = result.data?.paymentLinkId
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating payment link");
            return StatusCode(500, new { message = ex.Message ?? "Failed to create payment link" });
        }
    }

    // POST: api/payos/webhook
    [HttpPost("webhook")]
    public async Task<ActionResult> Webhook()
    {
        try
        {
            // Read raw body for signature verification
            using var reader = new StreamReader(Request.Body, Encoding.UTF8);
            var rawBody = await reader.ReadToEndAsync();
            
            var webhookData = JsonSerializer.Deserialize<PayOSWebhookRequest>(rawBody);
            if (webhookData == null || webhookData.Data == null)
            {
                _logger.LogError("Invalid webhook payload");
                return BadRequest(new { message = "Invalid webhook payload" });
            }

            var data = webhookData.Data;
            var signature = webhookData.Signature;

            if (string.IsNullOrEmpty(signature))
            {
                _logger.LogError("Webhook missing signature");
                return BadRequest(new { message = "Missing signature" });
            }

            // Verify signature
            var webhookDataForVerify = new WebhookData
            {
                code = data.Code ?? "",
                desc = data.Desc ?? "",
                amount = data.Amount,
                description = data.Description ?? "",
                orderCode = data.OrderCode,
                paymentLinkId = data.PaymentLinkId ?? "",
                reference = data.Reference ?? "",
                transactionDateTime = data.TransactionDateTime ?? "",
                currency = data.Currency ?? "",
                cancelUrl = data.CancelUrl ?? "",
                returnUrl = data.ReturnUrl ?? "",
                counterAccountBankId = data.CounterAccountBankId ?? "",
                counterAccountBankName = data.CounterAccountBankName ?? "",
                counterAccountName = data.CounterAccountName ?? "",
                counterAccountNumber = data.CounterAccountNumber ?? "",
                virtualAccountName = data.VirtualAccountName ?? "",
                virtualAccountNumber = data.VirtualAccountNumber ?? ""
            };

            var isValid = _payOSService.VerifySignature(webhookDataForVerify, signature);
            if (!isValid)
            {
                _logger.LogError("Invalid webhook signature");
                return BadRequest(new { message = "Invalid signature" });
            }

            // Find order by PayOS order code
            var order = await _mongoService.Orders.Find(o => o.PayosOrderCode == data.OrderCode).FirstOrDefaultAsync();
            if (order == null)
            {
                _logger.LogError("Order not found for PayOS order code: {OrderCode}", data.OrderCode);
                return NotFound(new { message = "Order not found" });
            }

            var previousPaymentStatus = order.PaymentStatus;

            // Update payment status based on PayOS payment status
            if (webhookData.Code == "00" && webhookData.Success == true && data.Status == "PAID")
            {
                order.PaymentStatus = "paid";

                // Check if order has preloaded accounts
                var productIds = order.Items.Select(i => i.ProductId).ToList();
                var products = await _mongoService.Products.Find(p => productIds.Contains(p.Id!)).ToListAsync();
                var productMap = products.ToDictionary(p => p.Id!);

                var hasPreloadedAccount = order.Items.Any(item =>
                {
                    if (!productMap.TryGetValue(item.ProductId, out var product)) return false;
                    return product.IsPreloadedAccount && product.PreloadedAccounts != null && product.PreloadedAccounts.Count > 0;
                });

                // If has preloaded account, auto-complete order
                if (hasPreloadedAccount && order.OrderStatus != "completed")
                {
                    try
                    {
                        await AutoCompleteOrderWithPreloadedAccountsAsync(order);
                        _logger.LogInformation("Auto-completed order {OrderId} with preloaded accounts", order.Id);
                    }
                    catch (Exception autoCompleteErr)
                    {
                        _logger.LogError(autoCompleteErr, "Error auto-completing order with preloaded accounts");
                        // Still save payment status even if auto-complete fails
                        order.UpdatedAt = DateTime.UtcNow;
                        await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);
                    }
                }
                else
                {
                    // Keep orderStatus (wait for admin confirmation) if no preloaded account
                    order.UpdatedAt = DateTime.UtcNow;
                    await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);
                }

                _logger.LogInformation("Order {OrderId} payment marked as paid via PayOS webhook", order.Id);

                // Auto-create subscriptions if order is already completed and now paid
                if (order.OrderStatus == "completed" && previousPaymentStatus != "paid")
                {
                    try
                    {
                        await CreateSubscriptionsFromOrderAsync(order);
                    }
                    catch (Exception subErr)
                    {
                        _logger.LogError(subErr, "Error creating subscriptions from PayOS webhook");
                    }
                }

                // Send payment success emails (non-blocking)
                if (previousPaymentStatus != "paid")
                {
                    var hasPreloaded = hasPreloadedAccount && order.OrderStatus == "completed";
                    if (!hasPreloaded)
                    {
                        try
                        {
                            await _emailService.SendPaymentSuccessEmailToUserAsync(order);
                            _logger.LogInformation("Payment success email sent to user");
                        }
                        catch (Exception emailErr)
                        {
                            _logger.LogWarning(emailErr, "Failed to send payment success email to user");
                        }
                    }

                    // Send combined email to admin
                    try
                    {
                        await _emailService.SendOrderNewAndPaidEmailToAdminAsync(order);
                        _logger.LogInformation("Order new and paid email sent to admin");
                    }
                    catch (Exception emailErr)
                    {
                        _logger.LogWarning(emailErr, "Failed to send order new and paid email to admin");
                    }
                }
            }
            else if (data.Status == "CANCELLED")
            {
                order.PaymentStatus = "pending";
                order.UpdatedAt = DateTime.UtcNow;
                await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);
                _logger.LogWarning("Order {OrderId} payment cancelled via PayOS webhook", order.Id);
            }
            else if (data.Status == "EXPIRED")
            {
                order.PaymentStatus = "failed";
                order.UpdatedAt = DateTime.UtcNow;
                await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);
                _logger.LogWarning("Order {OrderId} payment expired via PayOS webhook", order.Id);

                try
                {
                    await _emailService.SendPaymentExpiredEmailToUserAsync(order);
                    _logger.LogInformation("Payment expired email sent to user");
                }
                catch (Exception emailErr)
                {
                    _logger.LogWarning(emailErr, "Failed to send payment expired email to user");
                }
            }
            else if (webhookData.Code != "00" && webhookData.Success != true)
            {
                order.PaymentStatus = "failed";
                order.UpdatedAt = DateTime.UtcNow;
                await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);
                _logger.LogWarning("Order {OrderId} payment failed via PayOS webhook", order.Id);

                if (previousPaymentStatus != "failed")
                {
                    try
                    {
                        await _emailService.SendPaymentFailedEmailToUserAsync(order, "Thanh toán thất bại");
                        _logger.LogInformation("Payment failed email sent to user");
                    }
                    catch (Exception emailErr)
                    {
                        _logger.LogWarning(emailErr, "Failed to send payment failed email to user");
                    }
                }
            }

            // Always return 200 to acknowledge receipt
            return Ok(new { message = "Webhook received" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Webhook error");
            // Still return 200 to prevent PayOS from retrying
            return Ok(new { message = "Webhook received but processing failed" });
        }
    }

    // GET: api/payos/order-by-code/:payosOrderCode
    [HttpGet("order-by-code/{payosOrderCode}")]
    public async Task<ActionResult> GetOrderByCode(long payosOrderCode)
    {
        try
        {
            // Try to find order by payosOrderCode (as number)
            var order = await _mongoService.Orders.Find(o => o.PayosOrderCode == payosOrderCode).FirstOrDefaultAsync();

            if (order == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Order not found"
                });
            }

            return Ok(new
            {
                success = true,
                order = new
                {
                    _id = order.Id,
                    orderStatus = order.OrderStatus,
                    paymentStatus = order.PaymentStatus
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding order by PayOS code");
            return StatusCode(500, new
            {
                success = false,
                message = ex.Message ?? "Failed to find order"
            });
        }
    }

    // GET: api/payos/test
    [HttpGet("test")]
    public ActionResult<PayOSTestResponse> Test()
    {
        try
        {
            var hasClientId = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PAYOS_CLIENT_ID"));
            var hasApiKey = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PAYOS_API_KEY"));
            var hasChecksumKey = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PAYOS_CHECKSUM_KEY"));

            var config = new Dictionary<string, string>
            {
                ["PAYOS_CLIENT_ID"] = hasClientId ? "✅ Configured" : "❌ Missing",
                ["PAYOS_API_KEY"] = hasApiKey ? "✅ Configured" : "❌ Missing",
                ["PAYOS_CHECKSUM_KEY"] = hasChecksumKey ? "✅ Configured" : "❌ Missing",
                ["PAYOS_RETURN_URL"] = Environment.GetEnvironmentVariable("PAYOS_RETURN_URL") ?? "Using default",
                ["PAYOS_CANCEL_URL"] = Environment.GetEnvironmentVariable("PAYOS_CANCEL_URL") ?? "Using default",
                ["FRONTEND_URL"] = Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "Not set"
            };

            var allConfigured = hasClientId && hasApiKey && hasChecksumKey;

            return Ok(new PayOSTestResponse
            {
                Success = allConfigured,
                Message = allConfigured
                    ? "PayOS credentials are configured"
                    : "PayOS credentials are missing. Please check your .env file.",
                Config = config
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new PayOSTestResponse
            {
                Success = false,
                Message = ex.Message
            });
        }
    }

    // GET: api/payos/payment-info/:orderId
    [HttpGet("payment-info/{orderId}")]
    [Authorize]
    public async Task<ActionResult<PaymentInfoResponse>> GetPaymentInfo(string orderId)
    {
        try
        {
            var order = await _mongoService.Orders.Find(o => o.Id == orderId).FirstOrDefaultAsync();
            if (order == null)
            {
                return NotFound(new { message = "Order not found" });
            }

            // Check if user owns this order
            var userId = User.FindFirst("id")?.Value;
            if (order.UserId != null && order.UserId != userId)
            {
                return Forbid();
            }

            // If payment link exists, get latest info from PayOS
            if (!string.IsNullOrEmpty(order.PaymentLinkId) || order.PayosOrderCode.HasValue)
            {
                try
                {
                    var orderCode = order.PaymentLinkId != null && long.TryParse(order.PaymentLinkId, out var parsed) 
                        ? parsed 
                        : order.PayosOrderCode ?? 0;
                    
                    var paymentInfo = await _payOSService.GetPaymentInfo(orderCode);

                    // Update payment status if payment was completed
                    var previousPaymentStatus = order.PaymentStatus;
                    if (paymentInfo.data?.status == "PAID" && order.PaymentStatus != "paid")
                    {
                        order.PaymentStatus = "paid";

                        // Check if order has preloaded accounts
                        var productIds = order.Items.Select(i => i.ProductId).ToList();
                        var products = await _mongoService.Products.Find(p => productIds.Contains(p.Id!)).ToListAsync();
                        var productMap = products.ToDictionary(p => p.Id!);

                        var hasPreloadedAccount = order.Items.Any(item =>
                        {
                            if (!productMap.TryGetValue(item.ProductId, out var product)) return false;
                            return product.IsPreloadedAccount && product.PreloadedAccounts != null && product.PreloadedAccounts.Count > 0;
                        });

                        // If has preloaded account, auto-complete order
                        if (hasPreloadedAccount && order.OrderStatus != "completed")
                        {
                            try
                            {
                                await AutoCompleteOrderWithPreloadedAccountsAsync(order);
                                _logger.LogInformation("Auto-completed order {OrderId} with preloaded accounts (from payment info check)", order.Id);
                            }
                            catch (Exception autoCompleteErr)
                            {
                                _logger.LogError(autoCompleteErr, "Error auto-completing order with preloaded accounts");
                                order.UpdatedAt = DateTime.UtcNow;
                                await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);
                            }
                        }
                        else
                        {
                            order.UpdatedAt = DateTime.UtcNow;
                            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);
                        }

                        // Auto-create subscriptions if order is already completed and now paid
                        if (order.OrderStatus == "completed" && previousPaymentStatus != "paid")
                        {
                            try
                            {
                                await CreateSubscriptionsFromOrderAsync(order);
                            }
                            catch (Exception subErr)
                            {
                                _logger.LogError(subErr, "Error creating subscriptions from payment-info");
                            }
                        }

                        // Send payment success emails (non-blocking)
                        if (previousPaymentStatus != "paid")
                        {
                            var hasPreloaded = hasPreloadedAccount && order.OrderStatus == "completed";
                            if (!hasPreloaded)
                            {
                                try
                                {
                                    await _emailService.SendPaymentSuccessEmailToUserAsync(order);
                                    _logger.LogInformation("Payment success email sent to user");
                                }
                                catch (Exception emailErr)
                                {
                                    _logger.LogWarning(emailErr, "Failed to send payment success email to user");
                                }
                            }

                            try
                            {
                                await _emailService.SendOrderNewAndPaidEmailToAdminAsync(order);
                                _logger.LogInformation("Order new and paid email sent to admin");
                            }
                            catch (Exception emailErr)
                            {
                                _logger.LogWarning(emailErr, "Failed to send order new and paid email to admin");
                            }
                        }
                    }
                    else if (paymentInfo.data?.status == "EXPIRED")
                    {
                        if (order.PaymentStatus != "failed")
                        {
                            order.PaymentStatus = "failed";
                            order.UpdatedAt = DateTime.UtcNow;
                            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);

                            try
                            {
                                await _emailService.SendPaymentExpiredEmailToUserAsync(order);
                                _logger.LogInformation("Payment expired email sent to user");
                            }
                            catch (Exception emailErr)
                            {
                                _logger.LogWarning(emailErr, "Failed to send payment expired email to user");
                            }
                        }
                    }
                    else if (paymentInfo.data?.status == "CANCELLED" || (paymentInfo.data?.status != "PAID" && paymentInfo.data?.status != "PENDING"))
                    {
                        if (order.PaymentStatus != "failed")
                        {
                            order.PaymentStatus = "failed";
                            order.UpdatedAt = DateTime.UtcNow;
                            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);

                            if (previousPaymentStatus != "failed")
                            {
                                try
                                {
                                    await _emailService.SendPaymentFailedEmailToUserAsync(order, "Thanh toán thất bại");
                                    _logger.LogInformation("Payment failed email sent to user");
                                }
                                catch (Exception emailErr)
                                {
                                    _logger.LogWarning(emailErr, "Failed to send payment failed email to user");
                                }
                            }
                        }
                    }

                    return Ok(new PaymentInfoResponse
                    {
                        Success = true,
                        Order = new OrderInfoDto
                        {
                            Id = order.Id,
                            OrderStatus = order.OrderStatus,
                            PaymentStatus = order.PaymentStatus,
                            CheckoutUrl = order.CheckoutUrl,
                            QrCode = order.QrCode
                        },
                        PaymentInfo = paymentInfo.data
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error fetching payment info from PayOS");
                    // Return order info even if PayOS API fails
                    return Ok(new PaymentInfoResponse
                    {
                        Success = true,
                        Order = new OrderInfoDto
                        {
                            Id = order.Id,
                            OrderStatus = order.OrderStatus,
                            PaymentStatus = order.PaymentStatus,
                            CheckoutUrl = order.CheckoutUrl,
                            QrCode = order.QrCode
                        },
                        PaymentInfo = null
                    });
                }
            }

            // No payment link yet
            return Ok(new PaymentInfoResponse
            {
                Success = true,
                Order = new OrderInfoDto
                {
                    Id = order.Id,
                    OrderStatus = order.OrderStatus,
                    PaymentStatus = order.PaymentStatus,
                    CheckoutUrl = null,
                    QrCode = null
                },
                PaymentInfo = null
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting payment info");
            return StatusCode(500, new { message = ex.Message ?? "Failed to get payment info" });
        }
    }

    // Helper: Auto-complete order with preloaded accounts
    private async Task AutoCompleteOrderWithPreloadedAccountsAsync(Order order)
    {
        try
        {
            // Step 1: Update order status to 'confirmed'
            order.OrderStatus = "confirmed";
            order.ConfirmedAt = DateTime.UtcNow;
            order.UpdatedAt = DateTime.UtcNow;
            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);

            // Step 2: Update order status to 'processing'
            order.OrderStatus = "processing";
            order.ProcessingAt = DateTime.UtcNow;
            order.UpdatedAt = DateTime.UtcNow;
            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);

            // Step 3: Get all products from order items
            var productIds = order.Items.Select(i => i.ProductId).ToList();
            var products = await _mongoService.Products.Find(p => productIds.Contains(p.Id!)).ToListAsync();
            var productMap = products.ToDictionary(p => p.Id!);

            // Combine all completion instructions (unique, non-empty)
            var instructionsSet = new HashSet<string>();
            var deliveredAccounts = new List<(int ItemIndex, string Account)>();

            // Process each order item for preloaded accounts
            for (int i = 0; i < order.Items.Count; i++)
            {
                var item = order.Items[i];
                if (!productMap.TryGetValue(item.ProductId, out var product)) continue;

                // Collect completion instructions
                if (!string.IsNullOrWhiteSpace(product.CompletionInstructions))
                {
                    instructionsSet.Add(product.CompletionInstructions.Trim());
                }

                // Handle preloaded accounts - automatically get unused account
                if (product.IsPreloadedAccount && product.PreloadedAccounts != null && product.PreloadedAccounts.Count > 0)
                {
                    // Find 1 unused account
                    var availableAccount = product.PreloadedAccounts.FirstOrDefault(acc => !acc.Used);

                    if (availableAccount != null)
                    {
                        // Mark account as used
                        availableAccount.Used = true;
                        availableAccount.UsedAt = DateTime.UtcNow;
                        availableAccount.UsedForOrderId = order.Id;

                        // Save account to deliveredAccounts
                        deliveredAccounts.Add((i, availableAccount.Account));

                        // Decrease stock when account is used
                        if (product.Stock > 0)
                        {
                            product.Stock -= 1;
                        }

                        // Save product with account marked as used and stock decreased
                        product.UpdatedAt = DateTime.UtcNow;
                        await _mongoService.Products.ReplaceOneAsync(p => p.Id == product.Id, product);

                        _logger.LogInformation("Assigned preloaded account to order {OrderId}, item {ItemIndex}: {Username}, stock updated to {Stock}",
                            order.Id, i, availableAccount.Account.Split(':')[0], product.Stock);
                    }
                    else
                    {
                        _logger.LogWarning("No available preloaded account for product {ProductName} in order {OrderId}", product.Name, order.Id);
                    }
                }
            }

            // Join with newlines if multiple products have instructions
            var completionInstructions = string.Join("\n\n", instructionsSet);

            // Update order.items with deliveredAccount
            if (deliveredAccounts.Count > 0)
            {
                foreach (var (itemIndex, account) in deliveredAccounts)
                {
                    if (itemIndex < order.Items.Count)
                    {
                        order.Items[itemIndex].DeliveredAccount = account;
                    }
                }
            }

            // Deduct stock for all products when order is completed
            // Note: Preloaded accounts already had stock deducted above
            for (int i = 0; i < order.Items.Count; i++)
            {
                var item = order.Items[i];
                if (!productMap.TryGetValue(item.ProductId, out var product)) continue;

                // Skip preloaded accounts (already handled above)
                if (product.IsPreloadedAccount && product.PreloadedAccounts != null && product.PreloadedAccounts.Count > 0)
                {
                    continue;
                }

                // Deduct stock for regular products
                if (product.Stock >= item.Quantity)
                {
                    product.Stock -= item.Quantity;
                    product.UpdatedAt = DateTime.UtcNow;
                    await _mongoService.Products.ReplaceOneAsync(p => p.Id == product.Id, product);
                    _logger.LogInformation("Deducted stock for product {ProductName}: -{Quantity}, remaining: {Stock}", product.Name, item.Quantity, product.Stock);
                }
                else
                {
                    _logger.LogWarning("Insufficient stock for product {ProductName}: requested {Quantity}, available {Stock}", product.Name, item.Quantity, product.Stock);
                }
            }

            // Step 4: Update order status to 'completed'
            order.OrderStatus = "completed";
            order.CompletedAt = DateTime.UtcNow;
            order.UpdatedAt = DateTime.UtcNow;
            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);

            // Step 5: Send completed email to user (non-blocking) with completion instructions and accounts
            try
            {
                await _emailService.SendOrderCompletedEmailToUserAsync(order, completionInstructions);
                _logger.LogInformation("Order completed email sent to user");
            }
            catch (Exception emailErr)
            {
                _logger.LogWarning(emailErr, "Failed to send order completed email to user");
            }

            // Step 6: Auto-create subscriptions if order is paid
            if (order.PaymentStatus == "paid")
            {
                try
                {
                    await CreateSubscriptionsFromOrderAsync(order);
                }
                catch (Exception subErr)
                {
                    _logger.LogError(subErr, "Error creating subscriptions from auto-complete");
                }
            }
        }
        catch (Exception err)
        {
            _logger.LogError(err, "Error auto-completing order with preloaded accounts");
            throw; // Re-throw to let caller handle
        }
    }

    // Helper: Create subscriptions from completed and paid order
    private async Task CreateSubscriptionsFromOrderAsync(Order order)
    {
        // Get customer email (prefer userId email, fallback to order.customer.email)
        var customerEmail = order.Customer.Email;
        if (!string.IsNullOrEmpty(order.UserId))
        {
            var user = await _mongoService.Users.Find(u => u.Id == order.UserId).FirstOrDefaultAsync();
            if (user != null && !string.IsNullOrEmpty(user.Email))
            {
                customerEmail = user.Email;
            }
        }

        // Create subscription for each item in the order
        foreach (var item in order.Items)
        {
            try
            {
                // Get product details to calculate duration
                var product = await _mongoService.Products.Find(p => p.Id == item.ProductId).FirstOrDefaultAsync();
                if (product == null)
                {
                    _logger.LogWarning("Product {ProductId} not found for order {OrderId}", item.ProductId, order.Id);
                    continue;
                }

                // Calculate end date based on product name or billingCycle
                var startDate = order.CompletedAt ?? DateTime.UtcNow;
                var endDate = CalculateSubscriptionEndDate(product, item.Name, startDate);

                // Create subscription
                await _subscriptionService.SaveAsync(new SubscriptionData
                {
                    CustomerEmail = customerEmail.ToLower(),
                    ServiceName = item.Name,
                    StartDate = startDate,
                    EndDate = endDate,
                    ContactZalo = order.Customer.Phone ?? null,
                    ContactInstagram = null
                });

                _logger.LogInformation("Created subscription for {CustomerEmail} - {ServiceName}", customerEmail, item.Name);
            }
            catch (Exception subErr)
            {
                _logger.LogError(subErr, "Failed to create subscription for item {ItemName}", item.Name);
                // Continue with other items even if one fails
            }
        }
    }

    // Helper: Calculate subscription end date
    private DateTime CalculateSubscriptionEndDate(Product product, string itemName, DateTime startDate)
    {
        var endDate = startDate;

        // Try to parse duration from item name (e.g., "Canva Pro 1 Năm", "Netflix Premium 3 tháng", "Test 7 ngày")
        var nameMatch = Regex.Match(itemName, @"(\d+)\s*(năm|tháng|ngày|month|year|day|days)", RegexOptions.IgnoreCase);
        if (nameMatch.Success)
        {
            var duration = int.Parse(nameMatch.Groups[1].Value);
            var unit = nameMatch.Groups[2].Value.ToLower();

            if (unit == "năm" || unit == "year")
            {
                endDate = endDate.AddYears(duration);
            }
            else if (unit == "tháng" || unit == "month")
            {
                endDate = endDate.AddMonths(duration);
            }
            else if (unit == "ngày" || unit == "day" || unit == "days")
            {
                endDate = endDate.AddDays(duration);
            }
            return endDate;
        }

        // Fallback to product billingCycle
        if (!string.IsNullOrEmpty(product.BillingCycle))
        {
            var billingMatch = Regex.Match(product.BillingCycle, @"(\d+)\s*(năm|tháng|ngày|month|year|day|days)", RegexOptions.IgnoreCase);
            if (billingMatch.Success)
            {
                var duration = int.Parse(billingMatch.Groups[1].Value);
                var unit = billingMatch.Groups[2].Value.ToLower();

                if (unit == "năm" || unit == "year")
                {
                    endDate = endDate.AddYears(duration);
                }
                else if (unit == "tháng" || unit == "month")
                {
                    endDate = endDate.AddMonths(duration);
                }
                else if (unit == "ngày" || unit == "day" || unit == "days")
                {
                    endDate = endDate.AddDays(duration);
                }
                return endDate;
            }
        }

        // Default: 1 year if no duration found
        _logger.LogWarning("Could not parse duration from product \"{ItemName}\", defaulting to 1 year", itemName);
        return endDate.AddYears(1);
    }
}
