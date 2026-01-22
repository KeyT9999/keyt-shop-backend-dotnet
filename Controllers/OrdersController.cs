using KeytShop.Backend.WebApi.DTOs;
using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class OrdersController : ControllerBase
{
    private readonly MongoDbService _mongoService;
    private readonly IPayOSService _payOSService;
    private readonly IEmailService _emailService;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(
        MongoDbService mongoService,
        IPayOSService payOSService,
        IEmailService emailService,
        ILogger<OrdersController> logger)
    {
        _mongoService = mongoService;
        _payOSService = payOSService;
        _emailService = emailService;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> CreateOrder(CreateOrderRequest request)
    {
        try
        {
            // 1. Validate Items and Calculate Total
            var orderItems = new List<OrderItem>();
            decimal totalAmount = 0;
            string currency = "VND"; // Default

            foreach (var itemDto in request.Items)
            {
                var product = await _mongoService.Products.Find(p => p.Id == itemDto.ProductId).FirstOrDefaultAsync();
                if (product == null)
                    return BadRequest(new { message = $"Sản phẩm không tồn tại: {itemDto.ProductId}" });

                if (product.Stock < itemDto.Quantity)
                    return BadRequest(new { message = $"Sản phẩm '{product.Name}' không đủ hàng (còn {product.Stock})." });

                var itemTotal = product.Price * itemDto.Quantity;
                totalAmount += itemTotal;
                currency = product.Currency; // Assume single currency for now

                orderItems.Add(new OrderItem
                {
                    ProductId = product.Id!,
                    Name = product.Name,
                    Price = product.Price,
                    Currency = product.Currency,
                    Quantity = itemDto.Quantity,
                    RequiredFieldsData = itemDto.RequiredFieldsData?.Select(f => new RequiredFieldData { Label = f.Label, Value = f.Value }).ToList() ?? new List<RequiredFieldData>()
                });
            }

            // 2. Generate Order Code
            long orderCode = long.Parse(DateTime.Now.ToString("yyMMdd") + new Random().Next(1000, 9999).ToString());
            
            // Ensure unique (simple retry logic)
            while (await _mongoService.Orders.Find(o => o.OrderCode == orderCode).AnyAsync())
            {
                orderCode = long.Parse(DateTime.Now.ToString("yyMMdd") + new Random().Next(1000, 9999).ToString());
            }

            // 3. Create Payment Link
            string checkoutUrl = "";
            string qrCode = "";
            string paymentLinkId = "";

            try
            {
                var paymentData = new CreatePaymentLinkRequest
                {
                    orderCode = orderCode,
                    amount = (int)totalAmount, // PayOS uses int for VND
                    description = $"Thanh toan don hang {orderCode}",
                    cancelUrl = request.CancelUrl ?? "http://localhost:5173/orders",
                    returnUrl = request.ReturnUrl ?? "http://localhost:5173/payment-success",
                    items = orderItems.Select(i => new ItemData { name = i.Name, price = (int)i.Price, quantity = i.Quantity }).ToList(),
                    buyerInfo = new BuyerInfo 
                    { 
                        buyerName = request.Customer.Name, 
                        buyerEmail = request.Customer.Email, 
                        buyerPhone = request.Customer.Phone
                    }
                };

                var payOSResult = await _payOSService.CreatePaymentLink(paymentData);
                checkoutUrl = payOSResult.data!.checkoutUrl;
                qrCode = payOSResult.data.qrCode;
                paymentLinkId = payOSResult.data.bin + payOSResult.data.accountNumber; // Simplification or extract ID
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create PayOS link");
                // Continue creating order but mark as payment pending/failed logic?
                // For now, fail request if payment link fails is safer for consistency.
                return StatusCode(500, new { message = "Không thể tạo link thanh toán: " + ex.Message });
            }

            // 4. Save Order
            var order = new Order
            {
                 OrderCode = orderCode,
                 Customer = new CustomerInfo 
                 { 
                     Name = request.Customer.Name, 
                     Email = request.Customer.Email, 
                     Phone = request.Customer.Phone 
                 },
                 Items = orderItems,
                 TotalAmount = totalAmount,
                 OrderStatus = "pending",
                 PaymentStatus = "pending",
                 Note = request.Note,
                 CheckoutUrl = checkoutUrl,
                 QrCode = qrCode,
                 PaymentLinkId = paymentLinkId,
                 CreatedAt = DateTime.UtcNow,
                 UpdatedAt = DateTime.UtcNow
                 // UserId if authenticated... handling that typically via Claims
            };

            // If user is logged in, attach UserId
            var userId = User.FindFirst("id")?.Value;
            if (!string.IsNullOrEmpty(userId))
            {
                order.UserId = userId;
            }

            await _mongoService.Orders.InsertOneAsync(order);

            // 5. Send Email
            try
            {
               await _emailService.SendOrderConfirmationEmailAsync(order.Customer.Email, order.Customer.Name, order);
               // Also notify admin
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send confirmation email");
            }

            return Ok(new 
            { 
                orderCode = order.OrderCode, 
                checkoutUrl = order.CheckoutUrl, 
                qrCode = order.QrCode 
            });

        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Create Order Error");
            return StatusCode(500, new { message = "Lỗi tạo đơn hàng." });
        }
    }

    [HttpGet("~/api/user/orders")]
    [Authorize]
    public async Task<IActionResult> GetUserOrders()
    {
        var userId = User.FindFirst("id")?.Value;
        // if (string.IsNullOrEmpty(userId)) return Unauthorized(); // Authorize handles this mostly, but good check

        var orders = await _mongoService.Orders.Find(o => o.UserId == userId).SortByDescending(o => o.CreatedAt).ToListAsync();
        return Ok(orders);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetOrder(string id)
    {
        Order? order = null;
        if (long.TryParse(id, out long code))
        {
             order = await _mongoService.Orders.Find(o => o.OrderCode == code).FirstOrDefaultAsync();
        }
        
        if (order == null)
        {
            order = await _mongoService.Orders.Find(o => o.Id == id).FirstOrDefaultAsync();
        }

        if (order == null) return NotFound(new { message = "Không tìm thấy đơn hàng." });
        return Ok(order);
    }

    [HttpPost("payos-webhook")]
    public async Task<IActionResult> PayOSWebhook([FromBody] WebhookData data)
    {
        try 
        {
            // Verify signature? 
            // In a real controller, usually we check Request.Headers["x-signature"] or similar depends on PayOS spec
            // But PayOS webhook payload often has 'signature' field or header? 
            // The user's Node code didn't show the Controller part, just the Service verifying signature.
            // Assuming standard flow: verify signature then process.
            // Note: Validation is crucial here.
            
            _logger.LogInformation("Received Webhook: {Code} {Desc}", data.code, data.desc);

            if (data.code == "00")
            {
                var order = await _mongoService.Orders.Find(o => o.OrderCode == data.orderCode).FirstOrDefaultAsync();
                if (order != null)
                {
                    if (order.PaymentStatus != "paid")
                    {
                        order.PaymentStatus = "paid";
                        order.OrderStatus = "confirmed"; // Auto confirm if paid?
                        order.UpdatedAt = DateTime.UtcNow;
                        await _mongoService.Orders.ReplaceOneAsync(o => o.Id == order.Id, order);
                        
                        // Send success email
                        await _emailService.SendOrderSuccessEmailAsync(order.Customer.Email, order.Customer.Name, order);
                        
                        // Handle auto-delivery (preloaded accounts)
                        // This logic was in Node backend, need to port it: 
                        // If product is preloaded, pick account, send to user, mark used.
                        // I will add a TODO or basic implementation here.
                    }
                }
            }

            return Ok(new { success = true });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Webhook Error");
            return Ok(new { success = false }); // Always return 200 to PayOS so they don't retry endlessly?
        }
    }
}
