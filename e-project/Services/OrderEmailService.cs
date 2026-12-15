using System.Net;
using System.Net.Mail;

namespace e_project.Services
{
    /// <summary>
    /// Optional order email. Credentials come only from configuration /
    /// environment (Smtp:* settings) — never hard-coded. When SMTP is not
    /// configured the app simply skips sending and the order flow continues.
    /// </summary>
    public class OrderEmailService
    {
        private readonly IConfiguration _config;
        private readonly ILogger<OrderEmailService> _logger;

        public OrderEmailService(IConfiguration config, ILogger<OrderEmailService> logger)
        {
            _config = config;
            _logger = logger;
        }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_config["Smtp:Host"]) &&
            !string.IsNullOrWhiteSpace(_config["Smtp:FromEmail"]) &&
            !string.IsNullOrWhiteSpace(_config["Smtp:Username"]) &&
            !string.IsNullOrWhiteSpace(_config["Smtp:Password"]);

        public async Task<bool> TrySendAsync(string toEmail, string subject, string htmlBody)
        {
            if (!IsConfigured)
            {
                _logger.LogInformation("SMTP not configured; skipping email to {Email}.", toEmail);
                return false;
            }
            try
            {
                using var mail = new MailMessage
                {
                    From = new MailAddress(_config["Smtp:FromEmail"]!, _config["Smtp:FromName"] ?? "Online Images Hub"),
                    Subject = subject,
                    Body = htmlBody,
                    IsBodyHtml = true
                };
                mail.To.Add(toEmail);
                using var smtp = new SmtpClient(_config["Smtp:Host"], int.TryParse(_config["Smtp:Port"], out var port) ? port : 587)
                {
                    Credentials = new NetworkCredential(_config["Smtp:Username"], _config["Smtp:Password"]),
                    EnableSsl = true
                };
                await smtp.SendMailAsync(mail);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Order email to {Email} could not be sent.", toEmail);
                return false;
            }
        }
    }
}
