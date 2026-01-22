using KeytShop.Backend.WebApi.DTOs;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ChatGptController : ControllerBase
{
    private readonly IChatGptAccountService _chatGptAccountService;
    private readonly ILogger<ChatGptController> _logger;

    public ChatGptController(
        IChatGptAccountService chatGptAccountService,
        ILogger<ChatGptController> logger)
    {
        _chatGptAccountService = chatGptAccountService;
        _logger = logger;
    }

    private bool IsUserAdmin()
    {
        if (User.Identity?.IsAuthenticated != true) return false;
        var adminClaim = User.FindFirst("admin");
        return adminClaim != null && (adminClaim.Value == "true" || adminClaim.Value.ToLower() == "true");
    }

    // POST: api/chatgpt/get-otp
    [HttpPost("get-otp")]
    [Authorize]
    public async Task<ActionResult<GetOtpResponse>> GetOtp([FromBody] GetOtpRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.ChatgptEmail))
        {
            return BadRequest(new { message = "Vui lòng nhập email ChatGPT." });
        }

        try
        {
            var normalized = request.ChatgptEmail.Trim().ToLower();
            var account = await _chatGptAccountService.FindByEmailAsync(normalized);

            if (account == null)
            {
                return NotFound(new { message = "Không tìm thấy email ChatGPT trong hệ thống!" });
            }

            var otp = _chatGptAccountService.GenerateOtp(account.SecretKey);

            return Ok(new GetOtpResponse
            {
                Otp = otp,
                ChatgptEmail = account.ChatgptEmail
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting OTP");
            return StatusCode(500, new { message = "Có lỗi xảy ra khi tạo mã OTP." });
        }
    }

    // GET: api/chatgpt/accounts
    [HttpGet("accounts")]
    [Authorize]
    public async Task<ActionResult> GetAllAccounts()
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        try
        {
            var accounts = await _chatGptAccountService.GetAllChatGptAccountsAsync();
            return Ok(accounts);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching accounts");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    // POST: api/chatgpt/accounts
    [HttpPost("accounts")]
    [Authorize]
    public async Task<ActionResult<CreateChatGptAccountResponse>> CreateAccount([FromBody] CreateChatGptAccountRequest request)
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        if (request == null || string.IsNullOrWhiteSpace(request.ChatgptEmail) || string.IsNullOrWhiteSpace(request.SecretKey))
        {
            return BadRequest(new { message = "Email và Secret Key là bắt buộc." });
        }

        try
        {
            var normalized = request.ChatgptEmail.Trim().ToLower();
            var exists = await _chatGptAccountService.ExistsByEmailAsync(normalized);
            if (exists)
            {
                return Conflict(new { message = "Email ChatGPT đã tồn tại." });
            }

            var account = await _chatGptAccountService.SaveChatGptAccountAsync(new ChatGptAccountData
            {
                ChatgptEmail = normalized,
                SecretKey = request.SecretKey.Trim()
            });

            var otp = _chatGptAccountService.GenerateOtp(account.SecretKey);

            return StatusCode(201, new CreateChatGptAccountResponse
            {
                Account = account,
                Otp = otp
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating account");
            return StatusCode(500, new { message = "Server error" });
        }
    }

    // PUT: api/chatgpt/accounts/:id
    [HttpPut("accounts/{id}")]
    [Authorize]
    public async Task<ActionResult<UpdateChatGptAccountResponse>> UpdateAccount(string id, [FromBody] UpdateChatGptAccountRequest request)
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        try
        {
            var account = await _chatGptAccountService.UpdateChatGptAccountAsync(id, new ChatGptAccountData
            {
                ChatgptEmail = request.ChatgptEmail ?? "",
                SecretKey = request.SecretKey ?? ""
            });

            if (account == null)
            {
                return NotFound(new { message = "Không tìm thấy tài khoản." });
            }

            var otp = _chatGptAccountService.GenerateOtp(account.SecretKey);

            return Ok(new UpdateChatGptAccountResponse
            {
                Account = account,
                Otp = otp
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating account");
            if (ex.Message.Contains("đã tồn tại"))
            {
                return Conflict(new { message = ex.Message });
            }
            return StatusCode(500, new { message = "Server error" });
        }
    }

    // DELETE: api/chatgpt/accounts/:id
    [HttpDelete("accounts/{id}")]
    [Authorize]
    public async Task<ActionResult> DeleteAccount(string id)
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        try
        {
            var deleted = await _chatGptAccountService.DeleteChatGptAccountAsync(id);
            if (!deleted)
            {
                return NotFound(new { message = "Không tìm thấy tài khoản." });
            }

            return Ok(new { message = "Đã xóa tài khoản thành công." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting account");
            return StatusCode(500, new { message = "Server error" });
        }
    }
}
