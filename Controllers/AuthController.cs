using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BCrypt.Net;
using KeytShop.Backend.WebApi.DTOs;
using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using KeytShop.Backend.WebApi.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Microsoft.IdentityModel.Tokens;
using Google.Apis.Auth;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class AuthController : ControllerBase
{
    private readonly MongoDbService _mongoService;
    private readonly IEmailService _emailService;
    private readonly ITokenService _tokenService;
    private readonly IUserLoginHistoryService _historyService;
    private readonly JwtSettings _jwtSettings;
    private readonly GoogleSettings _googleSettings;

    public AuthController(
        MongoDbService mongoService,
        IEmailService emailService,
        ITokenService tokenService,
        IUserLoginHistoryService historyService,
        IOptions<JwtSettings> jwtSettings,
        IOptions<GoogleSettings> googleSettings)
    {
        _mongoService = mongoService;
        _emailService = emailService;
        _tokenService = tokenService;
        _historyService = historyService;
        _jwtSettings = jwtSettings.Value;
        _googleSettings = googleSettings.Value;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var existingUser = await _mongoService.Users.Find(u => u.Username == request.Username || u.Email == request.Email).FirstOrDefaultAsync();
        if (existingUser != null)
        {
            return Conflict(new { message = "Username hoặc email đã tồn tại." });
        }

        var verificationToken = _tokenService.GenerateRandomToken();
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.Password);

        var newUser = new User
        {
            Username = request.Username,
            Email = request.Email,
            Password = hashedPassword,
            DisplayName = request.DisplayName,
            LoginType = "login-common",
            EmailVerified = false,
            EmailVerificationToken = verificationToken,
            EmailVerificationExpires = DateTime.UtcNow.AddHours(24),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _mongoService.Users.InsertOneAsync(newUser);

        // Send emails
        await _emailService.SendVerificationEmailAsync(newUser.Email, newUser.Username, verificationToken);
        // await _emailService.SendWelcomeEmailAsync(newUser.Email, newUser.Username); // Only after verify? Node sends both immediately.

        var token = GenerateJwtToken(newUser);

        return StatusCode(201, new
        {
            user = new
            {
                id = newUser.Id,
                username = newUser.Username,
                email = newUser.Email,
                admin = newUser.IsAdmin,
                emailVerified = newUser.EmailVerified
            },
            token
        });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var filter = Builders<User>.Filter.Or(
            Builders<User>.Filter.Eq(u => u.Username, request.Username),
            Builders<User>.Filter.Eq(u => u.Email, request.Email ?? request.Username) // Fallback if using single field
        );

        var user = await _mongoService.Users.Find(filter).FirstOrDefaultAsync();
        if (user == null)
        {
            return NotFound(new { message = "Username không tồn tại." });
        }

        // Check password if login-common
        if (user.LoginType == "login-common" && !string.IsNullOrEmpty(request.Password))
        {
            bool isMatch = BCrypt.Net.BCrypt.Verify(request.Password, user.Password);
            if (!isMatch)
            {
                return Unauthorized(new { message = "Sai mật khẩu." });
            }
        }
        else if (user.LoginType == "login-google" && !string.IsNullOrEmpty(user.Password))
        {
             // Allow password login for google users if they set one later?
             bool isMatch = BCrypt.Net.BCrypt.Verify(request.Password, user.Password);
             if (!isMatch) return Unauthorized(new { message = "Sai mật khẩu." });
        }

        if (!user.EmailVerified)
        {
            return StatusCode(403, new { message = "Tài khoản chưa xác minh email.", code = "EMAIL_NOT_VERIFIED" });
        }

        // Login history
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var userAgent = Request.Headers["User-Agent"].ToString();
        await _historyService.RecordLoginAsync(user.Id!, ip, userAgent);

        var token = GenerateJwtToken(user);

        return Ok(new
        {
            user = new
            {
                id = user.Id,
                username = user.Username,
                email = user.Email,
                admin = user.IsAdmin,
                emailVerified = user.EmailVerified
            },
            token
        });
    }

    [HttpPost("google")]
    public async Task<IActionResult> GoogleLogin(GoogleLoginRequest request)
    {
        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings()
            {
                Audience = new List<string>() { _googleSettings.ClientId }
            };
            var payload = await GoogleJsonWebSignature.ValidateAsync(request.Credential, settings);

            var user = await _mongoService.Users.Find(u => u.Email == payload.Email).FirstOrDefaultAsync();
            if (user == null)
            {
                user = new User
                {
                    Username = payload.Email.Split('@')[0], // Simple username, might duplicate but User.Username should be unique? If index exists, it will fail.
                    // Better to use a safe username or check. 
                    // Let's assume email prefix is unique enough or append random chars if collision (handled by catch? no).
                    // Just appending random string to ensure uniqueness for now to be safe.
                    // Username = payload.Email.Split('@')[0] + "_" + Guid.NewGuid().ToString("N").Substring(0, 4),
                    Email = payload.Email,
                    DisplayName = payload.Name,
                    LoginType = "login-google",
                    EmailVerified = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    IsAdmin = false
                };
                
                // Check if username exists
                var existingUsername = await _mongoService.Users.Find(u => u.Username == user.Username).FirstOrDefaultAsync();
                if (existingUsername != null)
                {
                     user.Username = user.Username + "_" + Guid.NewGuid().ToString("N").Substring(0, 4);
                }

                await _mongoService.Users.InsertOneAsync(user);
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var userAgent = Request.Headers["User-Agent"].ToString();
            await _historyService.RecordLoginAsync(user.Id!, ip, userAgent);

            var token = GenerateJwtToken(user);
            return Ok(new
            {
                user = new
                {
                    id = user.Id,
                    username = user.Username,
                    email = user.Email,
                    admin = user.IsAdmin,
                    emailVerified = user.EmailVerified
                },
                token
            });
        }
        catch (InvalidJwtException)
        {
            return BadRequest(new { message = "Token Google không hợp lệ." });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "Lỗi xác thực Google.", error = ex.Message });
        }
    }

    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request)
    {
        var user = await _mongoService.Users.Find(u => u.EmailVerificationToken == request.Token && u.EmailVerificationExpires > DateTime.UtcNow).FirstOrDefaultAsync();
        
        if (user == null)
        {
            return BadRequest(new { message = "Link xác minh không hợp lệ hoặc đã hết hạn." });
        }

        user.EmailVerified = true;
        user.EmailVerificationToken = null;
        user.EmailVerificationExpires = null;
        
        await _mongoService.Users.ReplaceOneAsync(u => u.Id == user.Id, user);

        return Ok(new { message = "Xác minh email thành công." });
    }

    [HttpPost("resend-verification")]
    public async Task<IActionResult> ResendVerification(ResendVerificationRequest request)
    {
        var user = await _mongoService.Users.Find(u => u.Email == request.Email).FirstOrDefaultAsync();
        if (user == null)
        {
             // Security: Don't reveal user existence
             return Ok(new { message = "Link xác minh đã được gửi tới email của bạn (nếu tồn tại)." });
        }

        if (user.EmailVerified)
        {
            return Ok(new { message = "Email đã được xác minh." });
        }

        var token = _tokenService.GenerateRandomToken();
        user.EmailVerificationToken = token;
        user.EmailVerificationExpires = DateTime.UtcNow.AddHours(24);
        
        await _mongoService.Users.ReplaceOneAsync(u => u.Id == user.Id, user);
        await _emailService.SendVerificationEmailAsync(user.Email, user.Username, token);

        return Ok(new { message = "Link xác minh đã được gửi tới email của bạn." });
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
    {
        var user = await _mongoService.Users.Find(u => u.Email == request.Email).FirstOrDefaultAsync();
        if (user == null)
        {
            return Ok(new { message = "Email đặt lại mật khẩu đã được gửi (nếu tài khoản tồn tại)." });
        }

        var token = _tokenService.GenerateRandomToken();
        user.PasswordResetToken = token;
        user.PasswordResetExpires = DateTime.UtcNow.AddHours(1);

        await _mongoService.Users.ReplaceOneAsync(u => u.Id == user.Id, user);
        await _emailService.SendPasswordResetEmailAsync(user.Email, user.Username, token);

        return Ok(new { message = "Email đặt lại mật khẩu đã được gửi (nếu tài khoản tồn tại)." });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var user = await _mongoService.Users.Find(u => u.PasswordResetToken == request.Token && u.PasswordResetExpires > DateTime.UtcNow).FirstOrDefaultAsync();
        if (user == null)
        {
            return BadRequest(new { message = "Link không hợp lệ hoặc đã hết hạn." });
        }

        user.Password = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.PasswordResetToken = null;
        user.PasswordResetExpires = null;

        await _mongoService.Users.ReplaceOneAsync(u => u.Id == user.Id, user);

        return Ok(new { message = "Đặt lại mật khẩu thành công." });
    }

    private string GenerateJwtToken(User user)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.ASCII.GetBytes(_jwtSettings.Secret);
        
        var claims = new List<Claim>
        {
            new Claim("id", user.Id!),
            new Claim("username", user.Username),
            new Claim("admin", user.IsAdmin.ToString().ToLower()),
            new Claim("role", user.IsAdmin ? "admin" : "user")
        };

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpirationInMinutes), // In reality, update this to Days as per requirement
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature),
            Issuer = _jwtSettings.Issuer,
            Audience = _jwtSettings.Audience
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }
}
