using System.Net;
using System.Net.Mail;
using System.Text;
using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Settings;
using KeytShop.Backend.WebApi.Utils;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace KeytShop.Backend.WebApi.Services;

public class EmailService : IEmailService
{
    private readonly EmailSettings _emailSettings;
    private readonly ILogger<EmailService> _logger;
    private readonly IConfiguration _configuration;

    public EmailService(
        IOptions<EmailSettings> emailSettings,
        ILogger<EmailService> logger,
        IConfiguration configuration)
    {
        _emailSettings = emailSettings.Value;
        _logger = logger;
        _configuration = configuration;
    }

    private string GetFrontendUrl() => 
        Environment.GetEnvironmentVariable("FRONTEND_URL") ?? 
        _configuration["FrontendUrl"] ?? 
        "https://taphoakeyt.vercel.app";

    public string GetAdminEmail() => 
        _emailSettings.AdminEmail ?? 
        Environment.GetEnvironmentVariable("ADMIN_EMAIL") ?? 
        "trankimthang0207@gmail.com";

    private async Task SendEmailInternalAsync(string to, string subject, string htmlContent)
    {
        if (string.IsNullOrEmpty(_emailSettings.SmtpUser) || string.IsNullOrEmpty(_emailSettings.SmtpPass))
        {
            _logger.LogWarning("⚠️ SMTP credentials not set. Email to {To} with subject '{Subject}' was not sent.", to, subject);
            return;
        }

        try
        {
            using var client = new SmtpClient(_emailSettings.SmtpHost, _emailSettings.SmtpPort)
            {
                Credentials = new NetworkCredential(_emailSettings.SmtpUser, _emailSettings.SmtpPass),
                EnableSsl = true
            };

            var mailMessage = new MailMessage
            {
                From = new MailAddress(_emailSettings.FromEmail, _emailSettings.FromName),
                Subject = subject,
                Body = htmlContent,
                IsBodyHtml = true
            };
            mailMessage.To.Add(to);

            await client.SendMailAsync(mailMessage);
            _logger.LogInformation("✅ Email sent to {To}", to);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error sending email to {To}", to);
        }
    }

    public async Task SendEmailAsync(string to, string subject, string htmlContent)
    {
        await SendEmailInternalAsync(to, subject, htmlContent);
    }

    public async Task SendVerificationEmailAsync(string to, string name, string token)
    {
        // TODO: Build actual HTML template matching original
        string subject = "Xác minh email - Tiệm Tạp Hóa KeyT";
        string verifyLink = $"https://taphoakeyt.vercel.app/verify-email?token={token}";
        string content = $"<h1>Xin chào {name},</h1><p>Vui lòng xác minh email của bạn bằng cách click vào link: <a href='{verifyLink}'>{verifyLink}</a></p>";
        await SendEmailInternalAsync(to, subject, content);
    }

    public async Task SendPasswordResetEmailAsync(string to, string name, string token)
    {
         string subject = "Đặt lại mật khẩu - Tiệm Tạp Hóa KeyT";
         string resetLink = $"https://taphoakeyt.vercel.app/reset-password?token={token}";
         string content = $"<h1>Xin chào {name},</h1><p>Để đặt lại mật khẩu, click vào link: <a href='{resetLink}'>{resetLink}</a></p>";
         await SendEmailInternalAsync(to, subject, content);
    }

    public async Task SendOrderConfirmationEmailAsync(string to, string name, object orderDetails)
    {
         string subject = "Xác nhận đơn hàng - Tiệm Tạp Hóa KeyT";
         // TODO: Serialize orderDetails or use dynamic to build rich HTML
         string content = $"<h1>Cảm ơn {name} đã đặt hàng!</h1><p>Đơn hàng của bạn đang được xử lý.</p>";
         await SendEmailInternalAsync(to, subject, content);
    }

    public async Task SendOrderSuccessEmailAsync(string to, string name, object orderDetails)
    {
         string subject = "Đơn hàng hoàn tất - Tiệm Tạp Hóa KeyT";
         string content = $"<h1>Đơn hàng đã hoàn thành!</h1><p>Cảm ơn {name} đã sử dụng dịch vụ.</p>";
         await SendEmailInternalAsync(to, subject, content);
    }

    public async Task SendOrderStatusEmailAsync(string to, string name, string orderCode, string status, string note)
    {
        string subject = $"Cập nhật trạng thái đơn hàng #{orderCode}";
        string content = $"<h1>Đơn hàng #{orderCode}</h1><p>Trạng thái mới: {status}</p><p>Ghi chú: {note}</p>";
        await SendEmailInternalAsync(to, subject, content);
    }

    public async Task SendPaymentReminderEmailAsync(string to, string name, object orderDetails)
    {
        string subject = "Nhắc nhở thanh toán - Tiệm Tạp Hóa KeyT";
        string content = $"<h1>Xin chào {name},</h1><p>Bạn có đơn hàng chưa thanh toán.</p>";
        await SendEmailInternalAsync(to, subject, content);
    }

    public async Task SendLowStockAlertAsync(string productName, int currentStock)
    {
         if (string.IsNullOrEmpty(_emailSettings.AdminEmail)) return;
         
         string subject = $"[Cảnh báo] Sắp hết hàng: {productName}";
         string content = $"<p>Sản phẩm <strong>{productName}</strong> chỉ còn <strong>{currentStock}</strong> trong kho.</p>";
         await SendEmailInternalAsync(_emailSettings.AdminEmail, subject, content);
    }

    // Helper methods
    private string FormatPrice(decimal amount, string currency = "VND")
    {
        var normalizedCurrency = currency.Replace("VNĐ", "VND", StringComparison.OrdinalIgnoreCase)
            .Replace("VND", "VND", StringComparison.OrdinalIgnoreCase)
            .ToUpper();
        
        if (normalizedCurrency == "VND")
        {
            return $"{amount:N0} VNĐ";
        }
        return $"{amount:C}";
    }

    private string CreateEmailFooter()
    {
        var now = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
        var frontendUrl = GetFrontendUrl();
        return $@"
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
📧 Email này được gửi tự động, vui lòng không trả lời email này.
🔗 Website: {frontendUrl}
📞 Hỗ trợ Zalo: 0868899104
⏰ Thời gian gửi: {now}
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━";
    }

    private string CreateHtmlEmailWrapper(string content, string title)
    {
        var frontendUrl = GetFrontendUrl();
        return $@"
<!DOCTYPE html>
<html>
<head>
  <meta charset=""UTF-8"">
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
  <title>{title}</title>
</head>
<body style=""margin: 0; padding: 0; font-family: Arial, sans-serif; background-color: #f5f5f5;"">
  <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""background-color: #f5f5f5; padding: 20px;"">
    <tr>
      <td align=""center"">
        <table width=""600"" cellpadding=""0"" cellspacing=""0"" style=""background-color: #ffffff; border-radius: 8px; overflow: hidden; box-shadow: 0 2px 4px rgba(0,0,0,0.1);"">
          <tr>
            <td style=""background: linear-gradient(135deg, #2563eb 0%, #1d4ed8 100%); padding: 30px 20px; text-align: center;"">
              <h1 style=""margin: 0; color: #ffffff; font-size: 24px; font-weight: 700;"">🎯 Tiệm Tạp Hóa KeyT</h1>
            </td>
          </tr>
          <tr>
            <td style=""padding: 30px 20px;"">
              {content}
            </td>
          </tr>
          <tr>
            <td style=""background-color: #f9fafb; padding: 20px; text-align: center; border-top: 1px solid #e5e5e5; font-size: 12px; color: #6b7280;"">
              <p style=""margin: 5px 0;"">📧 Email tự động - Không trả lời email này</p>
              <p style=""margin: 5px 0;"">📞 Hỗ trợ: <a href=""https://zalo.me/84868899104"" style=""color: #2563eb;"">Zalo 0868899104</a></p>
              <p style=""margin: 5px 0;"">🔗 Website: <a href=""{frontendUrl}"" style=""color: #2563eb;"">{frontendUrl}</a></p>
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>";
    }

    // New email methods
    public async Task SendWelcomeEmailAsync(string to, string username)
    {
        var subject = "Chào mừng bạn đến với Tiệm Tạp Hóa KeyT";
        var frontendUrl = GetFrontendUrl();
        var now = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
        
        var text = $@"🎉 Xin chào {username},

Chào mừng bạn đến với Tiệm Tạp Hóa KeyT!

✅ Tài khoản của bạn đã được tạo thành công.
🚀 Bạn có thể đăng nhập và bắt đầu sử dụng dịch vụ ngay bây giờ.

🎯 Khám phá dịch vụ:
• Vui lòng truy cập website để xem danh sách và giá các dịch vụ
• Website: {frontendUrl}

🔒 Bảo mật tài khoản:
• Sử dụng mật khẩu mạnh
• Không chia sẻ thông tin đăng nhập
• Đăng xuất sau khi sử dụng xong

📞 Hỗ trợ khách hàng:
• Zalo: 0868899104

Trân trọng,
🎯 Đội ngũ Tiệm Tạp Hóa KeyT
{CreateEmailFooter()}";

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #1f2937; margin-top: 0;"">🎉 Chào mừng bạn đến với Tiệm Tạp Hóa KeyT!</h2>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Xin chào <strong>{username}</strong>,
      </p>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        ✅ Tài khoản của bạn đã được tạo thành công.<br>
        🚀 Bạn có thể đăng nhập và bắt đầu sử dụng dịch vụ ngay bây giờ.
      </p>
      <div style=""background-color: #dbeafe; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #2563eb;"">
        <p style=""margin: 0; color: #1e40af; font-size: 14px; line-height: 1.6;"">
          <strong>🎯 Khám phá dịch vụ:</strong><br>
          • Vui lòng truy cập website để xem danh sách và giá các dịch vụ<br>
          • Website: <a href=""{frontendUrl}"" style=""color: #2563eb;"">{frontendUrl}</a>
        </p>
      </div>
      <div style=""background-color: #fef3c7; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #f59e0b;"">
        <p style=""margin: 0; color: #92400e; font-size: 14px; line-height: 1.6;"">
          <strong>🔒 Bảo mật tài khoản:</strong><br>
          • Sử dụng mật khẩu mạnh<br>
          • Không chia sẻ thông tin đăng nhập<br>
          • Đăng xuất sau khi sử dụng xong
        </p>
      </div>", subject);

        await SendEmailInternalAsync(to, subject, html);
    }

    public async Task SendPaymentSuccessEmailToUserAsync(Order order)
    {
        var orderNumber = order.OrderCode;
        var subject = $"Thanh toán thành công - Đơn hàng #{orderNumber}";
        var frontendUrl = GetFrontendUrl();
        var orderUrl = $"{frontendUrl}/orders/{order.Id}";

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #059669; margin-top: 0;"">✅ Thanh toán thành công!</h2>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Xin chào <strong>{order.Customer.Name}</strong>,
      </p>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Chúng tôi đã nhận được thanh toán của bạn cho đơn hàng <strong>#{orderNumber}</strong>.
      </p>
      <div style=""background-color: #d1fae5; padding: 20px; border-radius: 8px; margin: 20px 0; border-left: 4px solid #059669;"">
        <p style=""margin: 0 0 10px 0; font-size: 14px; color: #065f46; font-weight: 600;"">Số tiền đã thanh toán:</p>
        <p style=""margin: 0; font-size: 24px; font-weight: 700; color: #059669;"">{FormatPrice(order.TotalAmount, order.Items.FirstOrDefault()?.Currency ?? "VND")}</p>
      </div>
      <div style=""background-color: #dbeafe; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #2563eb;"">
        <p style=""margin: 0; color: #1e40af; font-size: 14px; line-height: 1.6;"">
          <strong>📋 Bước tiếp theo:</strong><br>
          • Đơn hàng của bạn đang chờ admin xác nhận<br>
          • Thời gian xử lý dự kiến: 1-2 giờ làm việc<br>
          • Bạn sẽ nhận được email thông báo khi đơn hàng được xác nhận và xử lý
        </p>
      </div>
      <div style=""text-align: center; margin: 30px 0;"">
        <a href=""{orderUrl}"" style=""display: inline-block; padding: 15px 30px; background-color: #2563eb; color: #ffffff; text-decoration: none; border-radius: 6px; font-weight: 600; font-size: 16px;"">
          👁️ Xem chi tiết đơn hàng
        </a>
      </div>", subject);

        await SendEmailInternalAsync(order.Customer.Email, subject, html);
    }

    public async Task SendPaymentExpiredEmailToUserAsync(Order order)
    {
        var orderNumber = order.OrderCode;
        var subject = $"Link thanh toán hết hạn - Đơn hàng #{orderNumber}";
        var frontendUrl = GetFrontendUrl();
        var orderUrl = $"{frontendUrl}/orders/{order.Id}";

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #d97706; margin-top: 0;"">⏰ Link thanh toán đã hết hạn</h2>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Xin chào <strong>{order.Customer.Name}</strong>,
      </p>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Link thanh toán cho đơn hàng <strong>#{orderNumber}</strong> đã hết hạn.
      </p>
      <div style=""background-color: #fef3c7; padding: 20px; border-radius: 8px; margin: 20px 0; border-left: 4px solid #f59e0b;"">
        <p style=""margin: 0 0 10px 0; font-size: 14px; color: #92400e; font-weight: 600;"">Mã đơn hàng:</p>
        <p style=""margin: 0; font-size: 18px; font-weight: 700; color: #d97706;"">#{orderNumber}</p>
      </div>
      <div style=""background-color: #dbeafe; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #2563eb;"">
        <p style=""margin: 0; color: #1e40af; font-size: 14px; line-height: 1.6;"">
          <strong>📋 Bước tiếp theo:</strong><br>
          • Bạn có thể tạo link thanh toán mới bằng cách vào trang chi tiết đơn hàng<br>
          • Đơn hàng vẫn được giữ trong 24 giờ<br>
          • Vui lòng thanh toán sớm để đơn hàng được xử lý nhanh chóng
        </p>
      </div>
      <div style=""text-align: center; margin: 30px 0;"">
        <a href=""{orderUrl}"" style=""display: inline-block; padding: 15px 30px; background-color: #2563eb; color: #ffffff; text-decoration: none; border-radius: 6px; font-weight: 600; font-size: 16px;"">
          🔗 Tạo link thanh toán mới
        </a>
      </div>", subject);

        await SendEmailInternalAsync(order.Customer.Email, subject, html);
    }

    public async Task SendPaymentFailedEmailToUserAsync(Order order, string reason)
    {
        var orderNumber = order.OrderCode;
        var subject = $"Thanh toán thất bại - Đơn hàng #{orderNumber}";
        var frontendUrl = GetFrontendUrl();
        var orderUrl = $"{frontendUrl}/orders/{order.Id}";

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #dc2626; margin-top: 0;"">❌ Thanh toán thất bại</h2>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Xin chào <strong>{order.Customer.Name}</strong>,
      </p>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Thanh toán cho đơn hàng <strong>#{orderNumber}</strong> không thành công.
      </p>
      <div style=""background-color: #fee2e2; padding: 20px; border-radius: 8px; margin: 20px 0; border-left: 4px solid #dc2626;"">
        <p style=""margin: 0 0 10px 0; font-size: 14px; color: #991b1b; font-weight: 600;"">Mã đơn hàng:</p>
        <p style=""margin: 0; font-size: 18px; font-weight: 700; color: #dc2626;"">#{orderNumber}</p>
        {(string.IsNullOrEmpty(reason) ? "" : $"<p style=\"margin: 10px 0 0 0; color: #991b1b; font-size: 14px;\">Lý do: {reason}</p>")}
      </div>
      <div style=""background-color: #dbeafe; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #2563eb;"">
        <p style=""margin: 0; color: #1e40af; font-size: 14px; line-height: 1.6;"">
          <strong>📋 Bước tiếp theo:</strong><br>
          • Bạn có thể thanh toán lại đơn hàng bằng link bên dưới<br>
          • Đơn hàng vẫn được giữ trong 24 giờ<br>
          • Nếu cần hỗ trợ, vui lòng liên hệ: <a href=""https://zalo.me/84868899104"" style=""color: #2563eb;"">Zalo 0868899104</a>
        </p>
      </div>
      <div style=""text-align: center; margin: 30px 0;"">
        <a href=""{orderUrl}"" style=""display: inline-block; padding: 15px 30px; background-color: #2563eb; color: #ffffff; text-decoration: none; border-radius: 6px; font-weight: 600; font-size: 16px;"">
          💳 Thanh toán lại
        </a>
      </div>", subject);

        await SendEmailInternalAsync(order.Customer.Email, subject, html);
    }

    public async Task SendPaymentReminderEmailToUserAsync(Order order)
    {
        var orderNumber = order.OrderCode;
        var subject = $"⏰ Nhắc nhở thanh toán - Đơn hàng #{orderNumber}";
        var frontendUrl = GetFrontendUrl();
        var orderUrl = $"{frontendUrl}/orders/{order.Id}";
        var paymentUrl = order.CheckoutUrl ?? orderUrl;

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #d97706; margin-top: 0;"">⏰ Nhắc nhở thanh toán</h2>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Xin chào <strong>{order.Customer.Name}</strong>,
      </p>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Bạn có đơn hàng <strong>#{orderNumber}</strong> đang chờ thanh toán.
      </p>
      <div style=""background-color: #fef3c7; padding: 20px; border-radius: 8px; margin: 20px 0; border-left: 4px solid #f59e0b;"">
        <p style=""margin: 0 0 10px 0; font-size: 14px; color: #92400e; font-weight: 600;"">Tổng tiền cần thanh toán:</p>
        <p style=""margin: 0; font-size: 24px; font-weight: 700; color: #d97706;"">{FormatPrice(order.TotalAmount, order.Items.FirstOrDefault()?.Currency ?? "VND")}</p>
        <p style=""margin: 10px 0 0 0; font-size: 14px; color: #92400e;"">
          ⏰ Vui lòng thanh toán trong vòng 24 giờ để đơn hàng được xử lý
        </p>
      </div>
      <div style=""background-color: #dbeafe; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #2563eb;"">
        <p style=""margin: 0; color: #1e40af; font-size: 14px; line-height: 1.6;"">
          <strong>💡 Lưu ý:</strong><br>
          • Đơn hàng sẽ tự động hủy sau 24 giờ nếu chưa thanh toán<br>
          • Thanh toán sớm để đơn hàng được xử lý nhanh chóng<br>
          • Nếu đã thanh toán, vui lòng bỏ qua email này
        </p>
      </div>
      <div style=""text-align: center; margin: 30px 0;"">
        <a href=""{paymentUrl}"" style=""display: inline-block; padding: 15px 30px; background-color: #2563eb; color: #ffffff; text-decoration: none; border-radius: 6px; font-weight: 600; font-size: 16px;"">
          💳 Thanh toán ngay
        </a>
      </div>", subject);

        await SendEmailInternalAsync(order.Customer.Email, subject, html);
    }

    public async Task SendOrderNewAndPaidEmailToAdminAsync(Order order)
    {
        var adminEmail = GetAdminEmail();
        var orderNumber = order.OrderCode;
        var subject = $"[Đơn hàng mới - Đã thanh toán] #{orderNumber} - {FormatPrice(order.TotalAmount, order.Items.FirstOrDefault()?.Currency ?? "VND")}";
        var frontendUrl = GetFrontendUrl();
        var adminUrl = $"{frontendUrl}/admin/orders/{order.Id}";

        var itemsHtml = string.Join("", order.Items.Select((item, index) => $@"
        <tr>
          <td style=""padding: 10px; border-bottom: 1px solid #e5e5e5; text-align: center;"">{index + 1}</td>
          <td style=""padding: 10px; border-bottom: 1px solid #e5e5e5;"">{item.Name}</td>
          <td style=""padding: 10px; border-bottom: 1px solid #e5e5e5; text-align: center;"">{item.Quantity}</td>
          <td style=""padding: 10px; border-bottom: 1px solid #e5e5e5; text-align: right;"">{FormatPrice(item.Price, item.Currency)}</td>
        </tr>"));

        var requiredFieldsHtml = order.Items.Any(item => item.RequiredFieldsData != null && item.RequiredFieldsData.Count > 0)
            ? string.Join("", order.Items.Where(item => item.RequiredFieldsData != null && item.RequiredFieldsData.Count > 0)
                .Select(item => $@"
            <div style=""margin-top: 10px; padding: 10px; background-color: #fef3c7; border-radius: 6px; border-left: 3px solid #f59e0b;"">
              <strong>{item.Name}:</strong>
              {string.Join("", item.RequiredFieldsData.Select(field => $@"
                <p style=""margin: 5px 0; font-size: 14px;"">• <strong>{field.Label}:</strong> {field.Value}</p>
              "))}
            </div>"))
            : "";

        var hasSpecialNote = !string.IsNullOrWhiteSpace(order.Note);
        var hasRequiredFields = order.Items.Any(item => item.RequiredFieldsData != null && item.RequiredFieldsData.Count > 0);

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #059669; margin-top: 0;"">💰 Đơn hàng mới - Đã thanh toán thành công</h2>
      <div style=""background-color: #d1fae5; padding: 15px; border-radius: 8px; margin: 20px 0; border-left: 4px solid #059669;"">
        <p style=""margin: 0 0 10px 0; font-size: 18px; font-weight: 700; color: #065f46;"">Mã đơn hàng: #{orderNumber}</p>
        <p style=""margin: 0 0 5px 0; font-size: 14px; color: #064e3b;"">
          Ngày đặt: {order.CreatedAt:dd/MM/yyyy HH:mm:ss}
        </p>
        <p style=""margin: 5px 0 0; font-size: 20px; font-weight: 700; color: #059669;"">
          Số tiền đã thanh toán: {FormatPrice(order.TotalAmount, order.Items.FirstOrDefault()?.Currency ?? "VND")}
        </p>
      </div>
      <h3 style=""color: #1f2937; margin-top: 25px;"">👤 Thông tin khách hàng</h3>
      <div style=""background-color: #f9fafb; padding: 15px; border-radius: 6px; margin: 15px 0;"">
        <p style=""margin: 5px 0;""><strong>Tên:</strong> {order.Customer.Name}</p>
        <p style=""margin: 5px 0;""><strong>Email:</strong> {order.Customer.Email}</p>
        <p style=""margin: 5px 0;""><strong>Số điện thoại:</strong> {order.Customer.Phone}</p>
      </div>
      <h3 style=""color: #1f2937; margin-top: 25px;"">📦 Sản phẩm</h3>
      <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""border-collapse: collapse; margin: 15px 0;"">
        <thead>
          <tr style=""background-color: #f9fafb;"">
            <th style=""padding: 10px; text-align: left; border-bottom: 2px solid #e5e5e5; font-weight: 600; color: #374151;"">STT</th>
            <th style=""padding: 10px; text-align: left; border-bottom: 2px solid #e5e5e5; font-weight: 600; color: #374151;"">Sản phẩm</th>
            <th style=""padding: 10px; text-align: center; border-bottom: 2px solid #e5e5e5; font-weight: 600; color: #374151;"">SL</th>
            <th style=""padding: 10px; text-align: right; border-bottom: 2px solid #e5e5e5; font-weight: 600; color: #374151;"">Đơn giá</th>
          </tr>
        </thead>
        <tbody>
          {itemsHtml}
        </tbody>
        <tfoot>
          <tr>
            <td colspan=""3"" style=""padding: 12px; text-align: right; font-weight: 600; color: #374151; border-top: 2px solid #e5e5e5;"">Tổng tiền:</td>
            <td style=""padding: 12px; text-align: right; font-weight: 700; font-size: 16px; color: #059669; border-top: 2px solid #e5e5e5;"">{FormatPrice(order.TotalAmount, order.Items.FirstOrDefault()?.Currency ?? "VND")}</td>
          </tr>
        </tfoot>
      </table>
      {(string.IsNullOrEmpty(requiredFieldsHtml) ? "" : $@"
      <h3 style=""color: #1f2937; margin-top: 25px;"">⚠️ Thông tin bổ sung từ khách hàng</h3>
      {requiredFieldsHtml}")}
      {(hasSpecialNote ? $@"
      <h3 style=""color: #1f2937; margin-top: 25px;"">📝 Ghi chú khách hàng</h3>
      <div style=""background-color: #fef3c7; padding: 15px; border-radius: 6px; margin: 15px 0; border-left: 4px solid #f59e0b;"">
        <p style=""margin: 0; color: #78350f; white-space: pre-line;"">{order.Note}</p>
      </div>" : "")}
      {((hasSpecialNote || hasRequiredFields) ? @"
      <div style=""background-color: #fee2e2; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #dc2626;"">
        <p style=""margin: 0; color: #991b1b; font-size: 14px; line-height: 1.6;"">
          <strong>⚠️ Lưu ý:</strong> Đơn hàng này có yêu cầu đặc biệt. Vui lòng xem xét và xử lý cẩn thận.
        </p>
      </div>" : "")}
      <div style=""background-color: #fef3c7; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #f59e0b;"">
        <p style=""margin: 0; color: #92400e; font-size: 14px; line-height: 1.6;"">
          <strong>⚠️ Lưu ý:</strong> Đơn hàng đã thanh toán, cần xác nhận và xử lý sớm.
        </p>
      </div>
      <div style=""text-align: center; margin: 30px 0;"">
        <a href=""{adminUrl}"" style=""display: inline-block; padding: 15px 30px; background-color: #2563eb; color: #ffffff; text-decoration: none; border-radius: 6px; font-weight: 600; font-size: 16px;"">
          🔗 Xem và xử lý đơn hàng
        </a>
      </div>", subject);

        await SendEmailInternalAsync(adminEmail, subject, html);
    }

    public async Task SendOrderCompletedEmailToUserAsync(Order order, string? completionInstructions = null)
    {
        var orderNumber = order.OrderCode;
        var subject = $"🎉 Đơn hàng #{orderNumber} đã hoàn thành!";
        var frontendUrl = GetFrontendUrl();
        var orderUrl = $"{frontendUrl}/orders/{order.Id}";
        var reviewUrl = $"{frontendUrl}/orders/{order.Id}";

        var itemsList = string.Join("<br><br>", order.Items.Select(item =>
        {
            var itemInfo = $"• <strong>{item.Name}</strong> x{item.Quantity}";
            if (item.RequiredFieldsData != null && item.RequiredFieldsData.Count > 0)
            {
                itemInfo += "<br>" + string.Join("<br>", item.RequiredFieldsData.Select(field =>
                    $"  └ {field.Label}: <strong>{field.Value}</strong>"));
            }
            return itemInfo;
        }));

        var accountsHtml = "";
        var itemsWithAccount = order.Items.Where(item => !string.IsNullOrEmpty(item.DeliveredAccount)).ToList();
        if (itemsWithAccount.Any())
        {
            accountsHtml = $@"
      <div style=""background-color: #dbeafe; padding: 20px; border-radius: 8px; margin: 20px 0; border-left: 4px solid #2563eb;"">
        <h3 style=""color: #1e40af; margin-top: 0; margin-bottom: 15px; font-size: 18px;"">🔑 Thông tin tài khoản của bạn</h3>
        {string.Join("", itemsWithAccount.Select(item =>
        {
            var parts = item.DeliveredAccount!.Split(':');
            var username = parts.Length > 0 ? parts[0] : "N/A";
            var password = parts.Length > 1 ? parts[1] : "N/A";
            return $@"
        <div style=""margin-bottom: 16px; padding: 12px; background: #ffffff; border-radius: 6px; border: 1px solid #bfdbfe;"">
          <p style=""margin: 0 0 8px 0; font-weight: 600; color: #1e293b; font-size: 14px;"">{item.Name}:</p>
          <p style=""margin: 4px 0; color: #374151; font-size: 14px;"">
            👤 <strong>Username:</strong> <code style=""background: #f3f4f6; padding: 4px 8px; border-radius: 4px; font-family: monospace; color: #1f2937;"">{username}</code>
          </p>
          <p style=""margin: 4px 0; color: #374151; font-size: 14px;"">
            🔒 <strong>Password:</strong> <code style=""background: #f3f4f6; padding: 4px 8px; border-radius: 4px; font-family: monospace; color: #1f2937;"">{password}</code>
          </p>
        </div>";
        }))}
        <p style=""margin: 15px 0 0 0; color: #1e40af; font-size: 13px; line-height: 1.6;"">
          ⚠️ <strong>Lưu ý:</strong> Vui lòng lưu thông tin tài khoản này ở nơi an toàn. Nếu quên, vui lòng liên hệ hỗ trợ qua Zalo: <a href=""https://zalo.me/84868899104"" style=""color: #2563eb; text-decoration: underline;"">0868899104</a>
        </p>
      </div>";
        }

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #059669; margin-top: 0;"">🎉 Đơn hàng đã hoàn thành!</h2>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Xin chào <strong>{order.Customer.Name}</strong>,
      </p>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Đơn hàng <strong>#{orderNumber}</strong> của bạn đã được hoàn thành thành công!
      </p>
      <div style=""background-color: #d1fae5; padding: 20px; border-radius: 8px; margin: 20px 0; border-left: 4px solid #059669;"">
        <p style=""margin: 0 0 10px 0; font-size: 14px; color: #065f46; font-weight: 600;"">Thời gian hoàn thành:</p>
        <p style=""margin: 0; font-size: 16px; color: #059669;"">
          {(order.CompletedAt ?? DateTime.UtcNow):dd/MM/yyyy HH:mm:ss}
        </p>
      </div>
      <div style=""background-color: #f9fafb; padding: 15px; border-radius: 6px; margin: 20px 0;"">
        <p style=""margin: 0 0 10px 0; font-weight: 600; color: #374151;"">📦 Chi tiết sản phẩm/dịch vụ:</p>
        <div style=""color: #6b7280; line-height: 1.8;"">
          {itemsList}
        </div>
      </div>
      {accountsHtml}
      <div style=""background-color: #fef3c7; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #f59e0b;"">
        <p style=""margin: 0 0 10px 0; color: #92400e; font-size: 14px; font-weight: 600;"">
          <strong>💡 Hướng dẫn sử dụng:</strong>
        </p>
        {(string.IsNullOrWhiteSpace(completionInstructions) ? $@"
          <p style=""margin: 0; color: #92400e; font-size: 14px; line-height: 1.6;"">
            • Vui lòng kiểm tra thông tin sản phẩm/dịch vụ ở trên<br>
            • Nếu có vấn đề, vui lòng liên hệ hỗ trợ qua Zalo: <a href=""https://zalo.me/84868899104"" style=""color: #2563eb;"">0868899104</a><br>
            • Chúng tôi luôn sẵn sàng hỗ trợ bạn 24/7
          </p>" : $@"
          <div style=""color: #78350f; font-size: 14px; line-height: 1.8; white-space: pre-line; margin-bottom: 10px;"">
            {completionInstructions}
          </div>")}
      </div>
      <div style=""text-align: center; margin: 30px 0;"">
        <a href=""{reviewUrl}"" style=""display: inline-block; padding: 15px 30px; background-color: #10b981; color: #ffffff; text-decoration: none; border-radius: 6px; font-weight: 600; font-size: 16px; margin-right: 10px;"">
          ⭐ Đánh giá sản phẩm
        </a>
        <a href=""{orderUrl}"" style=""display: inline-block; padding: 15px 30px; background-color: #2563eb; color: #ffffff; text-decoration: none; border-radius: 6px; font-weight: 600; font-size: 16px;"">
          👁️ Xem chi tiết đơn hàng
        </a>
      </div>
      <div style=""background-color: #ede9fe; padding: 15px; border-radius: 6px; margin: 20px 0; text-align: center;"">
        <p style=""margin: 0; color: #6d28d9; font-size: 16px; line-height: 1.6;"">
          <strong>🙏 Cảm ơn bạn đã tin tưởng và sử dụng dịch vụ của chúng tôi!</strong>
        </p>
      </div>", subject);

        await SendEmailInternalAsync(order.Customer.Email, subject, html);
    }

    public async Task SendOrderCancelledEmailToUserAsync(Order order, string reason)
    {
        var orderNumber = order.OrderCode;
        var subject = $"Đơn hàng #{orderNumber} đã bị hủy";
        var frontendUrl = GetFrontendUrl();
        var orderUrl = $"{frontendUrl}/orders/{order.Id}";
        var shopUrl = $"{frontendUrl}/products";

        var refundInfo = order.PaymentStatus == "paid"
            ? @"<p style=""margin: 10px 0 0 0; color: #065f46; font-size: 14px; font-weight: 600;"">💰 Tiền sẽ được hoàn lại sau khi bạn gửi tin nhắn cho admin.</p><p style=""margin: 10px 0 0 0; color: #065f46; font-size: 14px;"">📷 Vui lòng chụp màn hình mail này và gửi Zalo cho admin <a href=""https://zalo.me/84868899104"" style=""color: #2563eb; font-weight: 600;"">0868899104</a> để hoàn lại tiền.</p>"
            : "";

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #dc2626; margin-top: 0;"">❌ Đơn hàng đã bị hủy</h2>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Xin chào <strong>{order.Customer.Name}</strong>,
      </p>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Rất tiếc, đơn hàng <strong>#{orderNumber}</strong> của bạn đã bị hủy.
      </p>
      <div style=""background-color: #fee2e2; padding: 20px; border-radius: 8px; margin: 20px 0; border-left: 4px solid #dc2626;"">
        <p style=""margin: 0 0 10px 0; font-size: 14px; color: #991b1b; font-weight: 600;"">Mã đơn hàng:</p>
        <p style=""margin: 0; font-size: 18px; font-weight: 700; color: #dc2626;"">#{orderNumber}</p>
        {refundInfo}
      </div>
      {(!string.IsNullOrEmpty(reason) ? $@"
      <div style=""background-color: #fef3c7; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #f59e0b;"">
        <p style=""margin: 0 0 5px 0; font-weight: 600; color: #92400e;"">📝 Lý do hủy:</p>
        <p style=""margin: 0; color: #78350f; white-space: pre-line;"">{reason}</p>
      </div>" : "")}
      <div style=""background-color: #dbeafe; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #2563eb;"">
        <p style=""margin: 0; color: #1e40af; font-size: 14px; line-height: 1.6;"">
          <strong>💡 Bạn có thể:</strong><br>
          • Đặt lại đơn hàng mới tại cửa hàng của chúng tôi<br>
          • Liên hệ hỗ trợ nếu có thắc mắc: <a href=""https://zalo.me/84868899104"" style=""color: #2563eb;"">Zalo 0868899104</a>
        </p>
      </div>
      <div style=""text-align: center; margin: 30px 0;"">
        <a href=""{shopUrl}"" style=""display: inline-block; padding: 15px 30px; background-color: #2563eb; color: #ffffff; text-decoration: none; border-radius: 6px; font-weight: 600; font-size: 16px;"">
          🛒 Đặt lại đơn hàng
        </a>
      </div>", subject);

        await SendEmailInternalAsync(order.Customer.Email, subject, html);
    }

    public async Task SendOrderPendingReminderEmailToAdminAsync(Order order, int hoursPending)
    {
        var adminEmail = GetAdminEmail();
        var orderNumber = order.OrderCode;
        var subject = $"[Nhắc nhở] Đơn hàng #{orderNumber} chờ xác nhận {hoursPending} giờ";
        var frontendUrl = GetFrontendUrl();
        var adminUrl = $"{frontendUrl}/admin/orders/{order.Id}";

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #d97706; margin-top: 0;"">⏰ Đơn hàng chờ xác nhận lâu</h2>
      <div style=""background-color: #fef3c7; padding: 20px; border-radius: 8px; margin: 20px 0; border-left: 4px solid #f59e0b;"">
        <p style=""margin: 0 0 10px 0; font-size: 18px; font-weight: 700; color: #92400e;"">Mã đơn hàng: #{orderNumber}</p>
        <p style=""margin: 0 0 10px 0; font-size: 16px; color: #d97706;"">
          ⏰ Đã chờ xác nhận: <strong>{hoursPending} giờ</strong>
        </p>
        <p style=""margin: 0; font-size: 14px; color: #78350f;"">
          Tổng tiền: {FormatPrice(order.TotalAmount, order.Items.FirstOrDefault()?.Currency ?? "VND")}
        </p>
      </div>
      <h3 style=""color: #1f2937; margin-top: 25px;"">👤 Thông tin khách hàng</h3>
      <div style=""background-color: #f9fafb; padding: 15px; border-radius: 6px; margin: 15px 0;"">
        <p style=""margin: 5px 0;""><strong>Tên:</strong> {order.Customer.Name}</p>
        <p style=""margin: 5px 0;""><strong>Email:</strong> {order.Customer.Email}</p>
        <p style=""margin: 5px 0;""><strong>Số điện thoại:</strong> {order.Customer.Phone}</p>
      </div>
      <div style=""background-color: #fee2e2; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #dc2626;"">
        <p style=""margin: 0; color: #991b1b; font-size: 14px; line-height: 1.6;"">
          <strong>⚠️ Lưu ý:</strong> Đơn hàng đã thanh toán nhưng chưa được xác nhận. Vui lòng xử lý sớm để đảm bảo trải nghiệm khách hàng tốt nhất.
        </p>
      </div>
      <div style=""text-align: center; margin: 30px 0;"">
        <a href=""{adminUrl}"" style=""display: inline-block; padding: 15px 30px; background-color: #2563eb; color: #ffffff; text-decoration: none; border-radius: 6px; font-weight: 600; font-size: 16px;"">
          🔗 Xem và xử lý đơn hàng
        </a>
      </div>", subject);

        await SendEmailInternalAsync(adminEmail, subject, html);
    }

    public async Task SendDailyOrderSummaryEmailToAdminAsync(DailyOrderStats stats, List<Order> ordersNeedingAttention)
    {
        var adminEmail = GetAdminEmail();
        var subject = $"[Tổng kết] Đơn hàng hôm nay - {DateTime.Now:dd/MM/yyyy}";
        var frontendUrl = GetFrontendUrl();
        var adminUrl = $"{frontendUrl}/admin/orders";

        var ordersHtml = ordersNeedingAttention != null && ordersNeedingAttention.Any()
            ? string.Join("", ordersNeedingAttention.Select(order =>
            {
                var orderNumber = order.Id?.Substring(Math.Max(0, order.Id.Length - 8)).ToUpper() ?? order.OrderCode.ToString();
                return $@"
        <tr>
          <td style=""padding: 10px; border-bottom: 1px solid #e5e5e5;"">
            <a href=""{frontendUrl}/admin/orders/{order.Id}"" style=""color: #2563eb; text-decoration: none;"">#{orderNumber}</a>
          </td>
          <td style=""padding: 10px; border-bottom: 1px solid #e5e5e5;"">{order.Customer.Name}</td>
          <td style=""padding: 10px; border-bottom: 1px solid #e5e5e5; text-align: right;"">{FormatPrice(order.TotalAmount, order.Items.FirstOrDefault()?.Currency ?? "VND")}</td>
          <td style=""padding: 10px; border-bottom: 1px solid #e5e5e5;"">{(order.OrderStatus == "pending" ? "Chờ xử lý" : order.OrderStatus)}</td>
        </tr>";
            }))
            : "<tr><td colspan=\"4\" style=\"padding: 15px; text-align: center; color: #6b7280;\">Không có đơn hàng cần chú ý</td></tr>";

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #1f2937; margin-top: 0;"">📊 Tổng kết đơn hàng hôm nay</h2>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Ngày: <strong>{DateTime.Now:dddd, dd MMMM yyyy}</strong>
      </p>
      <div style=""display: grid; grid-template-columns: repeat(2, 1fr); gap: 15px; margin: 20px 0;"">
        <div style=""background-color: #dbeafe; padding: 20px; border-radius: 8px; border-left: 4px solid #2563eb;"">
          <p style=""margin: 0 0 5px 0; font-size: 14px; color: #1e40af; font-weight: 600;"">Đơn hàng mới</p>
          <p style=""margin: 0; font-size: 28px; font-weight: 700; color: #2563eb;"">{stats.TodayOrders}</p>
        </div>
        <div style=""background-color: #fef3c7; padding: 20px; border-radius: 8px; border-left: 4px solid #f59e0b;"">
          <p style=""margin: 0 0 5px 0; font-size: 14px; color: #92400e; font-weight: 600;"">Chờ xác nhận</p>
          <p style=""margin: 0; font-size: 28px; font-weight: 700; color: #d97706;"">{stats.PendingConfirmation}</p>
        </div>
        <div style=""background-color: #ede9fe; padding: 20px; border-radius: 8px; border-left: 4px solid #7c3aed;"">
          <p style=""margin: 0 0 5px 0; font-size: 14px; color: #5b21b6; font-weight: 600;"">Đang xử lý</p>
          <p style=""margin: 0; font-size: 28px; font-weight: 700; color: #7c3aed;"">{stats.Processing}</p>
        </div>
        <div style=""background-color: #d1fae5; padding: 20px; border-radius: 8px; border-left: 4px solid #059669;"">
          <p style=""margin: 0 0 5px 0; font-size: 14px; color: #065f46; font-weight: 600;"">Doanh thu hôm nay</p>
          <p style=""margin: 0; font-size: 24px; font-weight: 700; color: #059669;"">{FormatPrice(stats.TodayRevenue, "VND")}</p>
        </div>
      </div>
      {(ordersNeedingAttention != null && ordersNeedingAttention.Any() ? $@"
      <h3 style=""color: #1f2937; margin-top: 30px;"">⚠️ Đơn hàng cần chú ý</h3>
      <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""border-collapse: collapse; margin: 15px 0;"">
        <thead>
          <tr style=""background-color: #f9fafb;"">
            <th style=""padding: 10px; text-align: left; border-bottom: 2px solid #e5e5e5; font-weight: 600; color: #374151;"">Mã đơn</th>
            <th style=""padding: 10px; text-align: left; border-bottom: 2px solid #e5e5e5; font-weight: 600; color: #374151;"">Khách hàng</th>
            <th style=""padding: 10px; text-align: right; border-bottom: 2px solid #e5e5e5; font-weight: 600; color: #374151;"">Tổng tiền</th>
            <th style=""padding: 10px; text-align: left; border-bottom: 2px solid #e5e5e5; font-weight: 600; color: #374151;"">Trạng thái</th>
          </tr>
        </thead>
        <tbody>
          {ordersHtml}
        </tbody>
      </table>" : "")}
      <div style=""text-align: center; margin: 30px 0;"">
        <a href=""{adminUrl}"" style=""display: inline-block; padding: 15px 30px; background-color: #2563eb; color: #ffffff; text-decoration: none; border-radius: 6px; font-weight: 600; font-size: 16px;"">
          🔗 Xem tất cả đơn hàng
        </a>
      </div>", subject);

        await SendEmailInternalAsync(adminEmail, subject, html);
    }

    public async Task SendSubscriptionExpiryReminderToCustomerAsync(string toEmail, string serviceName, DateTime endDate)
    {
        var subject = $"[Nhắc nhở] Gói \"{serviceName}\" sẽ hết hạn vào ngày mai ({DateUtil.FormatDate(endDate)}).";
        var endStr = DateUtil.FormatDate(endDate);
        
        var text = $@"💌 Hellooo bạn yêu 💕

Gói {serviceName} của bạn sẽ hết hạn vào ngày {endStr} đó ạ 🕒

Nếu muốn tiếp tục sử dụng, bạn cứ liên hệ sốp liền nha:
📱 Zalo: 0868899104

💖 Sốp chờ tin nhắn của ní đó ạ 💕

Nếu bạn đã gia hạn rồi hoặc không gia hạn xin vui lòng bỏ qua email này. Cảm ơn bạn nhiều nhe";

        var html = CreateHtmlEmailWrapper($@"
      <h2 style=""color: #1f2937; margin-top: 0;"">💌 Nhắc nhở hết hạn</h2>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Hellooo bạn yêu 💕
      </p>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        Gói <strong>{serviceName}</strong> của bạn sẽ hết hạn vào ngày <strong>{endStr}</strong> đó ạ 🕒
      </p>
      <div style=""background-color: #fef3c7; padding: 15px; border-radius: 6px; margin: 20px 0; border-left: 4px solid #f59e0b;"">
        <p style=""margin: 0; color: #92400e; font-size: 14px; line-height: 1.6;"">
          Nếu muốn tiếp tục sử dụng, bạn cứ liên hệ sốp liền nha:<br>
          📱 Zalo: <a href=""https://zalo.me/84868899104"" style=""color: #2563eb;"">0868899104</a>
        </p>
      </div>
      <p style=""color: #374151; font-size: 16px; line-height: 1.6;"">
        💖 Sốp chờ tin nhắn của ní đó ạ 💕
      </p>
      <p style=""color: #6b7280; font-size: 14px; line-height: 1.6;"">
        Nếu bạn đã gia hạn rồi hoặc không gia hạn xin vui lòng bỏ qua email này. Cảm ơn bạn nhiều nhe
      </p>", subject);

        await SendEmailInternalAsync(toEmail, subject, html);
    }

    public async Task SendSubscriptionExpiredToCustomerAsync(string toEmail, string serviceName, DateTime endDate)
    {
        var endStr = DateUtil.FormatDate(endDate);
        var subject = $"[Thông báo] Gói \"{serviceName}\" đã hết hạn ({endStr})";

        var html = CreateHtmlEmailWrapper($@"
      <div style=""text-align: center; padding: 20px 0;"">
        <h2 style=""color: #1E293B; margin: 0 0 16px 0; font-size: 1.5rem;"">Gói dịch vụ đã hết hạn</h2>
        <p style=""color: #64748B; font-size: 1rem; margin: 0 0 8px 0;"">Gói <strong style=""color: #F05A28;"">{serviceName}</strong> của bạn đã hết hạn vào ngày <strong>{endStr}</strong></p>
      </div>
      <div style=""background: #FEF2F2; border-left: 4px solid #EF4444; padding: 16px; margin: 24px 0; border-radius: 8px;"">
        <p style=""color: #991B1B; margin: 0; font-weight: 600; font-size: 0.95rem;"">
          ⚠️ Gói dịch vụ của bạn đã hết hạn. Vui lòng gia hạn để tiếp tục sử dụng.
        </p>
      </div>
      <div style=""text-align: center; margin: 32px 0;"">
        <p style=""color: #1E293B; font-size: 1rem; margin: 0 0 16px 0; font-weight: 600;"">Để gia hạn, vui lòng liên hệ:</p>
        <div style=""display: flex; justify-content: center;"">
          <a href=""https://zalo.me/0868899104"" style=""display: inline-block; padding: 12px 24px; background: #0068FF; color: white; text-decoration: none; border-radius: 8px; font-weight: 600; font-size: 0.95rem;"">
            📱 Liên hệ Zalo: 0868899104
          </a>
        </div>
      </div>
      <div style=""background: #F8FAFC; padding: 20px; border-radius: 12px; margin: 24px 0;"">
        <p style=""color: #64748B; margin: 0 0 12px 0; font-size: 0.9rem; font-weight: 600;"">Thông tin gói dịch vụ:</p>
        <table style=""width: 100%; border-collapse: collapse;"">
          <tr>
            <td style=""padding: 8px 0; color: #64748B; font-size: 0.9rem;"">Tên dịch vụ:</td>
            <td style=""padding: 8px 0; color: #1E293B; font-size: 0.9rem; font-weight: 600; text-align: right;"">{serviceName}</td>
          </tr>
          <tr>
            <td style=""padding: 8px 0; color: #64748B; font-size: 0.9rem;"">Ngày hết hạn:</td>
            <td style=""padding: 8px 0; color: #EF4444; font-size: 0.9rem; font-weight: 600; text-align: right;"">{endStr}</td>
          </tr>
        </table>
      </div>", subject);

        await SendEmailInternalAsync(toEmail, subject, html);
    }

    public async Task SendSubscriptionExpiryDigestToAdminAsync(List<ServiceSubscription> subscriptions)
    {
        if (subscriptions == null || subscriptions.Count == 0) return;

        var adminEmail = GetAdminEmail();
        var subject = "[Dự báo] Danh sách gói hết hạn vào ngày mai.";

        var lines = string.Join("\n", subscriptions.Select(s =>
        {
            var endStr = DateUtil.FormatDate(s.EndDate);
            var zalo = s.ContactZalo ?? "-";
            var instagram = s.ContactInstagram ?? "-";
            return $"- {endStr} | {s.ServiceName} | KH: {s.CustomerEmail} (Zalo: {zalo}, IG: {instagram})";
        }));

        var text = $"Các dịch vụ hết hạn vào ngày mai:\n\n{lines}\n\n— Hệ thống MailApp";

        await SendEmailInternalAsync(adminEmail, subject, $"<pre>{text}</pre>");
    }

    public async Task SendSubscriptionExpiryTodayDigestToAdminAsync(List<ServiceSubscription> subscriptions)
    {
        if (subscriptions == null || subscriptions.Count == 0) return;

        var adminEmail = GetAdminEmail();
        var subject = "[Hết hạn hôm nay] Danh sách gói hết hạn.";

        var lines = string.Join("\n", subscriptions.Select(s =>
        {
            var endStr = DateUtil.FormatDate(s.EndDate);
            var zalo = s.ContactZalo ?? "-";
            var instagram = s.ContactInstagram ?? "-";
            return $"- {endStr} | {s.ServiceName} | KH: {s.CustomerEmail} (Zalo: {zalo}, IG: {instagram})";
        }));

        var text = $"Các dịch vụ hết hạn hôm nay:\n\n{lines}\n\n— Hệ thống MailApp";

        await SendEmailInternalAsync(adminEmail, subject, $"<pre>{text}</pre>");
    }
}
