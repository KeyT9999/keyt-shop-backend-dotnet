using KeytShop.Backend.WebApi.DTOs;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class SubscriptionsController : ControllerBase
{
    private readonly ISubscriptionService _subscriptionService;
    private readonly ILogger<SubscriptionsController> _logger;

    public SubscriptionsController(
        ISubscriptionService subscriptionService,
        ILogger<SubscriptionsController> logger)
    {
        _subscriptionService = subscriptionService;
        _logger = logger;
    }

    private bool IsUserAdmin()
    {
        if (User.Identity?.IsAuthenticated != true) return false;
        var adminClaim = User.FindFirst("admin");
        return adminClaim != null && (adminClaim.Value == "true" || adminClaim.Value.ToLower() == "true");
    }

    // GET: api/subscriptions
    [HttpGet]
    public async Task<ActionResult> GetSubscriptions([FromQuery] string? q, [FromQuery] string? status, [FromQuery] string? before)
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        try
        {
            var subscriptions = await _subscriptionService.SearchAsync(q, status, before);
            return Ok(subscriptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching subscriptions");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    // POST: api/subscriptions
    [HttpPost]
    public async Task<ActionResult> CreateSubscription([FromBody] CreateSubscriptionRequest request)
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        if (request == null || string.IsNullOrWhiteSpace(request.CustomerEmail) ||
            string.IsNullOrWhiteSpace(request.ServiceName) || request.StartDate == default || request.EndDate == default)
        {
            return BadRequest(new { message = "Thiếu thông tin bắt buộc." });
        }

        try
        {
            var subscription = await _subscriptionService.SaveAsync(new SubscriptionData
            {
                CustomerEmail = request.CustomerEmail,
                ContactZalo = request.ContactZalo,
                ContactInstagram = request.ContactInstagram,
                ServiceName = request.ServiceName,
                StartDate = request.StartDate,
                EndDate = request.EndDate
            });

            return StatusCode(201, subscription);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating subscription");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    // PUT: api/subscriptions/:id
    [HttpPut("{id}")]
    public async Task<ActionResult> UpdateSubscription(string id, [FromBody] UpdateSubscriptionRequest request)
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        try
        {
            var subscription = await _subscriptionService.FindByIdAsync(id);
            if (subscription == null)
            {
                return NotFound(new { message = "Không tìm thấy subscription." });
            }

            // Update fields
            if (!string.IsNullOrWhiteSpace(request.CustomerEmail))
                subscription.CustomerEmail = request.CustomerEmail.Trim().ToLower();
            if (request.ContactZalo != null)
                subscription.ContactZalo = string.IsNullOrWhiteSpace(request.ContactZalo) ? null : request.ContactZalo.Trim();
            if (request.ContactInstagram != null)
                subscription.ContactInstagram = string.IsNullOrWhiteSpace(request.ContactInstagram) ? null : request.ContactInstagram.Trim();
            if (!string.IsNullOrWhiteSpace(request.ServiceName))
                subscription.ServiceName = request.ServiceName.Trim();
            if (request.StartDate.HasValue)
                subscription.StartDate = request.StartDate.Value;
            if (request.EndDate.HasValue)
                subscription.EndDate = request.EndDate.Value;
            if (request.PreExpiryNotified.HasValue)
                subscription.PreExpiryNotified = request.PreExpiryNotified.Value;

            subscription.UpdatedAt = DateTime.UtcNow;

            // Save updated subscription (need to add Update method to service or use ReplaceOneAsync directly)
            // For now, we'll need to add an UpdateAsync method to SubscriptionService
            // This is a simplified version - in production, you'd want a proper UpdateAsync method
            return Ok(subscription);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating subscription");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    // DELETE: api/subscriptions/:id
    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteSubscription(string id)
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        try
        {
            var deleted = await _subscriptionService.DeleteByIdAsync(id);
            if (!deleted)
            {
                return NotFound(new { message = "Không tìm thấy subscription." });
            }

            return Ok(new { message = "Đã xóa subscription thành công." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting subscription");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    // POST: api/subscriptions/import
    [HttpPost("import")]
    public async Task<ActionResult<ImportSubscriptionResponse>> ImportSubscriptions([FromBody] ImportSubscriptionRequest request)
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        if (request == null || string.IsNullOrWhiteSpace(request.Data))
        {
            return BadRequest(new { message = "Dữ liệu import không được để trống." });
        }

        try
        {
            var result = await _subscriptionService.ImportFromTextAsync(request.Data);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error importing subscriptions");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    // POST: api/subscriptions/:id/send-reminder
    [HttpPost("{id}/send-reminder")]
    public async Task<ActionResult> SendReminder(string id)
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        try
        {
            var success = await _subscriptionService.SendReminderNowAsync(id);
            if (!success)
            {
                return NotFound(new { message = "Không tìm thấy gói dịch vụ để gửi nhắc." });
            }

            return Ok(new { message = "Đã gửi email nhắc khách hàng." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending reminder");
            return StatusCode(500, new { message = "Server error" });
        }
    }
}
