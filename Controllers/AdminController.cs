using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Cryptography;
using System.Text;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class AdminController : ControllerBase
{
    private readonly MongoDbService _mongoService;
    private readonly IChatGptAccountService _chatGptAccountService;
    private readonly ISubscriptionService _subscriptionService;
    private readonly IUserLoginHistoryService _userLoginHistoryService;
    private readonly IEmailService _emailService;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        MongoDbService mongoService,
        IChatGptAccountService chatGptAccountService,
        ISubscriptionService subscriptionService,
        IUserLoginHistoryService userLoginHistoryService,
        IEmailService emailService,
        ILogger<AdminController> logger)
    {
        _mongoService = mongoService;
        _chatGptAccountService = chatGptAccountService;
        _subscriptionService = subscriptionService;
        _userLoginHistoryService = userLoginHistoryService;
        _emailService = emailService;
        _logger = logger;
    }

    /// <summary>
    /// Get admin dashboard stats
    /// GET /api/admin/dashboard/stats
    /// </summary>
    [HttpGet("dashboard/stats")]
    public async Task<IActionResult> GetDashboardStats()
    {
        try
        {
            var chatGptAccounts = await _chatGptAccountService.GetAllChatGptAccountsAsync();
            var subscriptions = await _subscriptionService.FindAllAsync();
            
            // Get OTP requests info
            var otpRequestsAggregation = await _mongoService.OtpRequests
                .Aggregate()
                .Group(
                    otp => otp.UserId,
                    g => new
                    {
                        UserId = g.Key,
                        Count = g.Count()
                    }
                )
                .ToListAsync();

            var totalOtpRequests = otpRequestsAggregation.Sum(x => x.Count);
            var totalOtpUsers = otpRequestsAggregation.Count;

            var now = DateTime.UtcNow;
            var activeSubscriptions = subscriptions.Count(s => s.EndDate >= now);
            var expiredSubscriptions = subscriptions.Count(s => s.EndDate < now);
            var endingTomorrow = await _subscriptionService.FindEndingTomorrowAsync();
            var endingToday = await _subscriptionService.FindEndingTodayAsync();

            return Ok(new
            {
                chatGptAccounts = new
                {
                    total = chatGptAccounts.Count
                },
                subscriptions = new
                {
                    total = subscriptions.Count,
                    active = activeSubscriptions,
                    expired = expiredSubscriptions,
                    endingTomorrow = endingTomorrow.Count,
                    endingToday = endingToday.Count
                },
                otpRequests = new
                {
                    totalUsers = totalOtpUsers,
                    totalRequests = totalOtpRequests
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching dashboard stats");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Get user login history
    /// GET /api/admin/user-login-history/:userId
    /// </summary>
    [HttpGet("user-login-history/{userId}")]
    public async Task<IActionResult> GetUserLoginHistory(string userId)
    {
        try
        {
            var user = await _mongoService.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
            if (user == null)
            {
                return NotFound(new { message = "Không tìm thấy user." });
            }

            var history = await _userLoginHistoryService.GetLoginHistoryByUserAsync(userId);
            var historyAsc = await _userLoginHistoryService.GetLoginHistoryByUserAscAsync(userId);
            var first2Ips = await _userLoginHistoryService.GetFirst2DistinctIpsAsync(userId);
            var distinctIpCount = await _userLoginHistoryService.CountDistinctIpByUserAsync(userId);

            return Ok(new
            {
                user,
                history,
                first2Ips,
                distinctIpCount
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching user login history");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Get OTP requests stats
    /// GET /api/admin/otp-requests
    /// </summary>
    [HttpGet("otp-requests")]
    public async Task<IActionResult> GetOtpRequests()
    {
        try
        {
            var otpInfos = await GetAllUsersOtpInfoAsync();
            return Ok(otpInfos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching OTP requests");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Get all users (for admin)
    /// GET /api/admin/users
    /// </summary>
    [HttpGet("users")]
    public async Task<IActionResult> GetUsers()
    {
        try
        {
            var users = await _mongoService.Users
                .Find(_ => true)
                .SortByDescending(u => u.CreatedAt)
                .ToListAsync();

            var otpInfos = await GetAllUsersOtpInfoAsync();

            // Create map for easy lookup
            var otpInfoMap = new Dictionary<string, object>();
            foreach (var info in otpInfos)
            {
                if (info.user != null && !string.IsNullOrEmpty(info.user.Id))
                {
                    otpInfoMap[info.user.Id] = new
                    {
                        user = info.user,
                        count = info.count,
                        lastRequest = info.lastRequest
                    };
                }
            }

            return Ok(new
            {
                users = users.Select(u => new
                {
                    _id = u.Id,
                    username = u.Username,
                    email = u.Email,
                    admin = u.IsAdmin
                }),
                otpInfoMap
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching users");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Create new user (Admin only)
    /// POST /api/admin/users
    /// </summary>
    [HttpPost("users")]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
    {
        try
        {
            // Validation
            if (string.IsNullOrWhiteSpace(request.Username) || request.Username.Length < 6)
            {
                return BadRequest(new { errors = new[] { new { msg = "Username phải có ít nhất 6 ký tự" } } });
            }

            if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains("@"))
            {
                return BadRequest(new { errors = new[] { new { msg = "Email không hợp lệ" } } });
            }

            if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
            {
                return BadRequest(new { errors = new[] { new { msg = "Password phải có ít nhất 6 ký tự" } } });
            }

            // Check if username already exists
            var existingUsername = await _mongoService.Users.Find(u => u.Username == request.Username).FirstOrDefaultAsync();
            if (existingUsername != null)
            {
                return Conflict(new { message = "Username đã tồn tại" });
            }

            // Check if email already exists
            var existingEmail = await _mongoService.Users.Find(u => u.Email == request.Email).FirstOrDefaultAsync();
            if (existingEmail != null)
            {
                return Conflict(new { message = "Email đã tồn tại" });
            }

            // Hash password
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

            // Create user
            var user = new User
            {
                Username = request.Username.Trim(),
                Email = request.Email.Trim().ToLower(),
                Password = passwordHash,
                IsAdmin = request.Admin ?? false,
                EmailVerified = true, // Admin created users are auto-verified
                LoginType = "login-common",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await _mongoService.Users.InsertOneAsync(user);

            return StatusCode(201, new
            {
                message = "Tạo user thành công",
                user = new
                {
                    _id = user.Id,
                    username = user.Username,
                    email = user.Email,
                    admin = user.IsAdmin
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating user");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Update user (Admin only)
    /// PUT /api/admin/users/:userId
    /// </summary>
    [HttpPut("users/{userId}")]
    public async Task<IActionResult> UpdateUser(string userId, [FromBody] UpdateUserRequest request)
    {
        try
        {
            var user = await _mongoService.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
            if (user == null)
            {
                return NotFound(new { message = "Không tìm thấy user" });
            }

            // Validation
            if (!string.IsNullOrWhiteSpace(request.Username) && request.Username.Length < 6)
            {
                return BadRequest(new { errors = new[] { new { msg = "Username phải có ít nhất 6 ký tự" } } });
            }

            if (!string.IsNullOrWhiteSpace(request.Email) && !request.Email.Contains("@"))
            {
                return BadRequest(new { errors = new[] { new { msg = "Email không hợp lệ" } } });
            }

            if (!string.IsNullOrWhiteSpace(request.Password) && request.Password.Length < 6)
            {
                return BadRequest(new { errors = new[] { new { msg = "Password phải có ít nhất 6 ký tự" } } });
            }

            // Check username uniqueness if changing
            if (!string.IsNullOrWhiteSpace(request.Username) && request.Username != user.Username)
            {
                var existingUsername = await _mongoService.Users.Find(u => u.Username == request.Username).FirstOrDefaultAsync();
                if (existingUsername != null)
                {
                    return Conflict(new { message = "Username đã tồn tại" });
                }
                user.Username = request.Username.Trim();
            }

            // Check email uniqueness if changing
            if (!string.IsNullOrWhiteSpace(request.Email) && request.Email != user.Email)
            {
                var existingEmail = await _mongoService.Users.Find(u => u.Email == request.Email).FirstOrDefaultAsync();
                if (existingEmail != null)
                {
                    return Conflict(new { message = "Email đã tồn tại" });
                }
                user.Email = request.Email.Trim().ToLower();
            }

            // Update password if provided
            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                user.Password = BCrypt.Net.BCrypt.HashPassword(request.Password);
            }

            // Update admin status
            if (request.Admin.HasValue)
            {
                user.IsAdmin = request.Admin.Value;
            }

            user.UpdatedAt = DateTime.UtcNow;
            await _mongoService.Users.ReplaceOneAsync(u => u.Id == userId, user);

        return Ok(new
            {
                message = "Cập nhật user thành công",
                user = new
                {
                    _id = user.Id,
                    username = user.Username,
                    email = user.Email,
                    admin = user.IsAdmin
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Delete user (Admin only)
    /// DELETE /api/admin/users/:userId
    /// </summary>
    [HttpDelete("users/{userId}")]
    public async Task<IActionResult> DeleteUser(string userId)
    {
        try
        {
            // TODO: Get current user from JWT token and prevent deleting yourself
            // if (userId == currentUserId) {
            //     return BadRequest(new { message = "Không thể xóa chính mình" });
            // }

            var user = await _mongoService.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
            if (user == null)
            {
                return NotFound(new { message = "Không tìm thấy user" });
            }

            await _mongoService.Users.DeleteOneAsync(u => u.Id == userId);

            return Ok(new { message = "Đã xóa user thành công" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting user");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Get order statistics (Admin only)
    /// GET /api/admin/orders/stats
    /// </summary>
    [HttpGet("orders/stats")]
    public async Task<IActionResult> GetOrderStats()
    {
        try
        {
            var now = DateTime.UtcNow;

            // Start of today: 00:00:00.000 (local time)
            var startOfToday = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, 0);
            // End of today: 23:59:59.999 (local time)
            var endOfToday = new DateTime(now.Year, now.Month, now.Day, 23, 59, 59, 999);

            // Start of week: Monday of current week
            var startOfWeek = now;
            var dayOfWeek = (int)now.DayOfWeek;
            var diff = now.Day - dayOfWeek + (dayOfWeek == 0 ? -6 : 1); // Adjust when day is Sunday
            startOfWeek = new DateTime(now.Year, now.Month, diff, 0, 0, 0, 0);

            // Start of month: ngày 1, 00:00:00.000
            var startOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, 0);
            // End of month: hiện tại
            var endOfMonth = now;

            // Start of year: ngày 1 tháng 1, 00:00:00.000
            var startOfYear = new DateTime(now.Year, 1, 1, 0, 0, 0, 0);
            // End of year: hiện tại
            var endOfYear = now;

            // Tổng đơn hàng hôm nay
            var todayOrders = await _mongoService.Orders
                .CountDocumentsAsync(o => o.CreatedAt >= startOfToday && o.CreatedAt <= endOfToday);

            // Đơn chờ xác nhận
            var pendingConfirmation = await _mongoService.Orders
                .CountDocumentsAsync(o => o.OrderStatus == "pending");

            // Đơn đang xử lý
            var processing = await _mongoService.Orders
                .CountDocumentsAsync(o => o.OrderStatus == "processing");

            // Doanh thu hôm nay
            var todayOrdersList = await _mongoService.Orders
                .Find(o => o.CreatedAt >= startOfToday && o.CreatedAt <= endOfToday &&
                          (o.PaymentStatus == "paid") &&
                          o.OrderStatus != "cancelled")
                .ToListAsync();
            var todayRevenue = todayOrdersList.Sum(o => o.TotalAmount);

            // Doanh thu tháng này
            var monthOrdersList = await _mongoService.Orders
                .Find(o => o.CreatedAt >= startOfMonth && o.CreatedAt <= endOfMonth &&
                          (o.PaymentStatus == "paid") &&
                          o.OrderStatus != "cancelled")
                .ToListAsync();
            var monthRevenue = monthOrdersList.Sum(o => o.TotalAmount);

            // Doanh thu tuần này
            var weekOrdersList = await _mongoService.Orders
                .Find(o => o.CreatedAt >= startOfWeek && o.CreatedAt <= now &&
                          (o.PaymentStatus == "paid") &&
                          o.OrderStatus != "cancelled")
                .ToListAsync();
            var weekRevenue = weekOrdersList.Sum(o => o.TotalAmount);

            // Doanh thu năm này
            var yearOrdersList = await _mongoService.Orders
                .Find(o => o.CreatedAt >= startOfYear && o.CreatedAt <= endOfYear &&
                          (o.PaymentStatus == "paid") &&
                          o.OrderStatus != "cancelled")
                .ToListAsync();
            var yearRevenue = yearOrdersList.Sum(o => o.TotalAmount);

            return Ok(new
            {
                todayOrders,
                pendingConfirmation,
                processing,
                todayRevenue,
                weekRevenue,
                monthRevenue,
                yearRevenue
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching order stats");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Get all orders (Admin only) with filters, search, pagination
    /// GET /api/admin/orders
    /// </summary>
    [HttpGet("orders")]
    public async Task<IActionResult> GetOrders(
        [FromQuery] string? orderStatus,
        [FromQuery] string? paymentStatus,
        [FromQuery] string? search,
        [FromQuery] string? startDate,
        [FromQuery] string? endDate,
        [FromQuery] string? customerEmail,
        [FromQuery] string? customerPhone,
        [FromQuery] string? customerName,
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        [FromQuery] string sortBy = "date",
        [FromQuery] string sortOrder = "desc")
    {
        try
        {
            var filterBuilder = Builders<Order>.Filter;
            var filters = new List<FilterDefinition<Order>>();

            // Filter by orderStatus
            if (!string.IsNullOrEmpty(orderStatus))
            {
                filters.Add(filterBuilder.Eq(o => o.OrderStatus, orderStatus));
            }

            // Filter by paymentStatus
            if (!string.IsNullOrEmpty(paymentStatus))
            {
                filters.Add(filterBuilder.Eq(o => o.PaymentStatus, paymentStatus));
            }

            // Date range filter
            if (!string.IsNullOrEmpty(startDate) || !string.IsNullOrEmpty(endDate))
            {
                var dateFilter = filterBuilder.Empty;
                if (DateTime.TryParse(startDate, out var start))
                {
                    dateFilter &= filterBuilder.Gte(o => o.CreatedAt, start);
                }
                if (DateTime.TryParse(endDate, out var end))
                {
                    end = end.Date.AddDays(1).AddTicks(-1); // Include entire end date
                    dateFilter &= filterBuilder.Lte(o => o.CreatedAt, end);
                }
                if (dateFilter != filterBuilder.Empty)
                {
                    filters.Add(dateFilter);
                }
            }

            // Customer filters
            if (!string.IsNullOrEmpty(customerEmail))
            {
                filters.Add(filterBuilder.Regex(o => o.Customer.Email, new BsonRegularExpression(customerEmail, "i")));
            }
            if (!string.IsNullOrEmpty(customerPhone))
            {
                filters.Add(filterBuilder.Regex(o => o.Customer.Phone, new BsonRegularExpression(customerPhone, "i")));
            }
            if (!string.IsNullOrEmpty(customerName))
            {
                filters.Add(filterBuilder.Regex(o => o.Customer.Name, new BsonRegularExpression(customerName, "i")));
            }

            // Search filter
            if (!string.IsNullOrEmpty(search))
            {
                var searchRegex = new BsonRegularExpression(search, "i");
                var searchFilters = new List<FilterDefinition<Order>>
                {
                    filterBuilder.Regex(o => o.Customer.Name, searchRegex),
                    filterBuilder.Regex(o => o.Customer.Email, searchRegex),
                    filterBuilder.Regex(o => o.Customer.Phone, searchRegex)
                };

                if (long.TryParse(search, out var orderCode))
                {
                    searchFilters.Add(filterBuilder.Eq(o => o.OrderCode, orderCode));
                }

                filters.Add(filterBuilder.Or(searchFilters));
            }

            var finalFilter = filters.Count > 0 ? filterBuilder.And(filters) : filterBuilder.Empty;

            // Build sort
            SortDefinition<Order> sort = sortBy switch
            {
                "amount" => sortOrder == "asc"
                    ? Builders<Order>.Sort.Ascending(o => o.TotalAmount)
                    : Builders<Order>.Sort.Descending(o => o.TotalAmount),
                "status" => sortOrder == "asc"
                    ? Builders<Order>.Sort.Ascending(o => o.OrderStatus)
                    : Builders<Order>.Sort.Descending(o => o.OrderStatus),
                _ => sortOrder == "asc"
                    ? Builders<Order>.Sort.Ascending(o => o.CreatedAt)
                    : Builders<Order>.Sort.Descending(o => o.CreatedAt)
            };

            // Pagination
            var skip = (page - 1) * limit;
            var total = await _mongoService.Orders.CountDocumentsAsync(finalFilter);
            var orders = await _mongoService.Orders
                .Find(finalFilter)
                .Sort(sort)
                .Skip(skip)
                .Limit(limit)
                .ToListAsync();

            var totalPages = (int)Math.Ceiling((double)total / limit);

            return Ok(new
            {
                orders,
                total,
                page,
                limit,
                totalPages
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching orders");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Get order by ID (Admin only)
    /// GET /api/admin/orders/:id
    /// </summary>
    [HttpGet("orders/{id}")]
    public async Task<IActionResult> GetOrderById(string id)
    {
        try
        {
            var order = await _mongoService.Orders.Find(o => o.Id == id).FirstOrDefaultAsync();
            if (order == null)
            {
                return NotFound(new { message = "Không tìm thấy đơn hàng" });
            }

            return Ok(order);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching order");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Confirm order (Admin only)
    /// PUT /api/admin/orders/:id/confirm
    /// </summary>
    [HttpPut("orders/{id}/confirm")]
    public async Task<IActionResult> ConfirmOrder(string id)
    {
        try
        {
            var order = await _mongoService.Orders.Find(o => o.Id == id).FirstOrDefaultAsync();
            if (order == null)
            {
                return NotFound(new { message = "Không tìm thấy đơn hàng" });
            }

            if (order.OrderStatus != "pending")
            {
                return BadRequest(new { message = "Chỉ có thể xác nhận đơn hàng ở trạng thái pending" });
            }

            order.OrderStatus = "confirmed";
            order.ConfirmedAt = DateTime.UtcNow;
            // TODO: Get confirmedBy from JWT token
            // order.ConfirmedBy = User.FindFirst("id")?.Value;
            order.UpdatedAt = DateTime.UtcNow;
            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == id, order);

            // Send confirmation email (non-blocking)
            try
            {
                await _emailService.SendOrderConfirmedEmailToUserAsync(order);
            }
            catch (Exception emailEx)
            {
                _logger.LogWarning(emailEx, "Failed to send order confirmed email");
            }

            return Ok(new
            {
                message = "Đã xác nhận đơn hàng thành công",
                order
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error confirming order");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Start processing order (Admin only)
    /// PUT /api/admin/orders/:id/processing
    /// </summary>
    [HttpPut("orders/{id}/processing")]
    public async Task<IActionResult> StartProcessingOrder(string id)
    {
        try
        {
            var order = await _mongoService.Orders.Find(o => o.Id == id).FirstOrDefaultAsync();
            if (order == null)
            {
                return NotFound(new { message = "Không tìm thấy đơn hàng" });
            }

            if (order.OrderStatus != "confirmed")
            {
                return BadRequest(new { message = "Chỉ có thể bắt đầu xử lý đơn hàng đã được xác nhận" });
            }

            order.OrderStatus = "processing";
            order.ProcessingAt = DateTime.UtcNow;
            order.UpdatedAt = DateTime.UtcNow;
            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == id, order);

            // Send processing email (non-blocking)
            try
            {
                await _emailService.SendOrderProcessingEmailToUserAsync(order);
            }
            catch (Exception emailEx)
            {
                _logger.LogWarning(emailEx, "Failed to send order processing email");
            }

            return Ok(new
            {
                message = "Đã bắt đầu xử lý đơn hàng",
                order
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting order processing");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Complete order (Admin only)
    /// PUT /api/admin/orders/:id/complete
    /// </summary>
    [HttpPut("orders/{id}/complete")]
    public async Task<IActionResult> CompleteOrder(string id)
    {
        try
        {
            var order = await _mongoService.Orders.Find(o => o.Id == id).FirstOrDefaultAsync();
            if (order == null)
            {
                return NotFound(new { message = "Không tìm thấy đơn hàng" });
            }

            if (order.OrderStatus != "processing")
            {
                return BadRequest(new { message = "Chỉ có thể hoàn thành đơn hàng đang xử lý" });
            }

            order.OrderStatus = "completed";
            order.CompletedAt = DateTime.UtcNow;
            order.UpdatedAt = DateTime.UtcNow;
            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == id, order);

            // Auto-create subscriptions if order is paid and completed
            if (order.PaymentStatus == "paid")
            {
                try
                {
                    var customerEmail = order.Customer.Email;
                    foreach (var item in order.Items)
                    {
                        try
                        {
                            var product = await _mongoService.Products.Find(p => p.Id == item.ProductId).FirstOrDefaultAsync();
                            if (product == null) continue;

                            var startDate = order.CompletedAt ?? DateTime.UtcNow;
                            var endDate = CalculateSubscriptionEndDate(product, item.Name, startDate);

                            await _subscriptionService.SaveAsync(new SubscriptionData
                            {
                                CustomerEmail = customerEmail.ToLower(),
                                ServiceName = item.Name,
                                StartDate = startDate,
                                EndDate = endDate,
                                ContactZalo = order.Customer.Phone ?? null,
                                ContactInstagram = null
                            });
                        }
                        catch (Exception subEx)
                        {
                            _logger.LogWarning(subEx, "Failed to create subscription for item {ItemName}", item.Name);
                        }
                    }
                }
                catch (Exception subEx)
                {
                    _logger.LogWarning(subEx, "Error creating subscriptions");
                }
            }

            // Handle preloaded accounts and completion instructions
            var completionInstructions = new List<string>();
            try
            {
                foreach (var item in order.Items)
                {
                    var product = await _mongoService.Products.Find(p => p.Id == item.ProductId).FirstOrDefaultAsync();
                    if (product == null) continue;

                    if (!string.IsNullOrWhiteSpace(product.CompletionInstructions))
                    {
                        completionInstructions.Add(product.CompletionInstructions.Trim());
                    }

                    // Handle preloaded accounts
                    if (product.IsPreloadedAccount && product.PreloadedAccounts != null && product.PreloadedAccounts.Count > 0)
                    {
                        var availableAccount = product.PreloadedAccounts.FirstOrDefault(acc => !acc.Used);
                        if (availableAccount != null)
                        {
                            availableAccount.Used = true;
                            availableAccount.UsedAt = DateTime.UtcNow;
                            availableAccount.UsedForOrderId = order.Id;

                            // Update order item with delivered account
                            var orderItem = order.Items.FirstOrDefault(i => i.ProductId == item.ProductId);
                            if (orderItem != null)
                            {
                                orderItem.DeliveredAccount = availableAccount.Account;
                            }

                            // Reduce stock
                            if (product.Stock > 0)
                            {
                                product.Stock -= 1;
                            }

                            await _mongoService.Products.ReplaceOneAsync(p => p.Id == product.Id, product);
                        }
                    }
                    else
                    {
                        // Deduct stock for regular products
                        if (product.Stock >= item.Quantity)
                        {
                            product.Stock -= item.Quantity;
                            await _mongoService.Products.ReplaceOneAsync(p => p.Id == product.Id, product);
                        }
                    }
                }

                // Update order with delivered accounts
                await _mongoService.Orders.ReplaceOneAsync(o => o.Id == id, order);
            }
            catch (Exception instrEx)
            {
                _logger.LogWarning(instrEx, "Error handling completion instructions or accounts");
            }

            // Send completed email (non-blocking)
            try
            {
                var instructions = string.Join("\n\n", completionInstructions.Distinct());
                await _emailService.SendOrderCompletedEmailToUserAsync(order, instructions);
            }
            catch (Exception emailEx)
            {
                _logger.LogWarning(emailEx, "Failed to send order completed email");
            }

            return Ok(new
            {
                message = "Đã hoàn thành đơn hàng",
                order
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error completing order");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Cancel order (Admin only)
    /// PUT /api/admin/orders/:id/cancel
    /// </summary>
    [HttpPut("orders/{id}/cancel")]
    public async Task<IActionResult> CancelOrder(string id, [FromBody] CancelOrderRequest? request)
    {
        try
        {
            var order = await _mongoService.Orders.Find(o => o.Id == id).FirstOrDefaultAsync();
            if (order == null)
            {
                return NotFound(new { message = "Không tìm thấy đơn hàng" });
            }

            if (order.OrderStatus == "completed")
            {
                return BadRequest(new { message = "Không thể hủy đơn hàng đã hoàn thành" });
            }

            if (order.OrderStatus == "cancelled")
            {
                return BadRequest(new { message = "Đơn hàng đã bị hủy" });
            }

            order.OrderStatus = "cancelled";
            order.UpdatedAt = DateTime.UtcNow;
            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == id, order);

            // Send cancellation email (non-blocking)
            try
            {
                var reason = request?.Reason ?? request?.CancelReason;
                await _emailService.SendOrderCancelledEmailToUserAsync(order, reason);
            }
            catch (Exception emailEx)
            {
                _logger.LogWarning(emailEx, "Failed to send order cancelled email");
            }

            return Ok(new
            {
                message = "Đã hủy đơn hàng",
                order
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling order");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    /// <summary>
    /// Update order (Admin only) - for adminNotes and other fields
    /// PUT /api/admin/orders/:id
    /// </summary>
    [HttpPut("orders/{id}")]
    public async Task<IActionResult> UpdateOrder(string id, [FromBody] UpdateOrderRequest request)
    {
        try
        {
            var order = await _mongoService.Orders.Find(o => o.Id == id).FirstOrDefaultAsync();
            if (order == null)
            {
                return NotFound(new { message = "Không tìm thấy đơn hàng" });
            }

            if (!string.IsNullOrWhiteSpace(request.AdminNotes))
            {
                order.AdminNotes = request.AdminNotes;
            }

            if (!string.IsNullOrWhiteSpace(request.OrderStatus))
            {
                var validStatuses = new[] { "pending", "confirmed", "processing", "completed", "cancelled" };
                if (validStatuses.Contains(request.OrderStatus))
                {
                    order.OrderStatus = request.OrderStatus;
                }
            }

            if (!string.IsNullOrWhiteSpace(request.PaymentStatus))
            {
                var validStatuses = new[] { "pending", "paid", "failed" };
                if (validStatuses.Contains(request.PaymentStatus))
                {
                    order.PaymentStatus = request.PaymentStatus;
                }
            }

            order.UpdatedAt = DateTime.UtcNow;
            await _mongoService.Orders.ReplaceOneAsync(o => o.Id == id, order);

            return Ok(new
            {
                message = "Đã cập nhật đơn hàng",
                order
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating order");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    // Helper method to get all users OTP info
    private async Task<List<(User? user, int count, DateTime? lastRequest)>> GetAllUsersOtpInfoAsync()
    {
        var aggregation = await _mongoService.OtpRequests
            .Aggregate()
            .Group(
                otp => otp.UserId,
                g => new
                {
                    UserId = g.Key,
                    Count = g.Count(),
                    LastRequest = g.Max(x => x.RequestedAt)
                }
            )
            .ToListAsync();

        var result = new List<(User?, int, DateTime?)>();
        foreach (var item in aggregation)
        {
            var user = await _mongoService.Users.Find(u => u.Id == item.UserId).FirstOrDefaultAsync();
            result.Add((user, item.Count, item.LastRequest));
        }

        return result;
    }

    // Helper method to calculate subscription end date
    private DateTime CalculateSubscriptionEndDate(Product product, string itemName, DateTime startDate)
    {
        var endDate = startDate;

        // Try to parse duration from item name (e.g., "Canva Pro 1 Năm", "Netflix Premium 3 tháng", "Test 7 ngày")
        var nameMatch = System.Text.RegularExpressions.Regex.Match(itemName, @"(\d+)\s*(năm|tháng|ngày|month|year|day|days)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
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
        if (!string.IsNullOrWhiteSpace(product.BillingCycle))
        {
            var billingMatch = System.Text.RegularExpressions.Regex.Match(product.BillingCycle, @"(\d+)\s*(năm|tháng|ngày|month|year|day|days)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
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

public class CreateUserRequest
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool? Admin { get; set; }
}

public class UpdateUserRequest
{
    public string? Username { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
    public bool? Admin { get; set; }
}

public class CancelOrderRequest
{
    public string? Reason { get; set; }
    public string? CancelReason { get; set; }
}

public class UpdateOrderRequest
{
    public string? AdminNotes { get; set; }
    public string? OrderStatus { get; set; }
    public string? PaymentStatus { get; set; }
}
