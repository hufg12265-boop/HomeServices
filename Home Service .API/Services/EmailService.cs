using System.Net;
using System.Net.Mail;

namespace HomeServices.Api.Services;

// Sends emails through SMTP when it is configured (Smtp:Host, Smtp:User, Smtp:Password).
// If it is not configured, nothing is sent and the caller gets false.
public class EmailService(IConfiguration config, ILogger<EmailService> logger)
{
    public async Task<bool> TrySendAsync(string to, string subject, string body)
    {
        var host = config["Smtp:Host"];
        var user = config["Smtp:User"];
        var password = config["Smtp:Password"];

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("SMTP is not configured, so no email was sent.");
            return false;
        }

        try
        {
            var port = int.TryParse(config["Smtp:Port"], out var p) ? p : 587;
            using var client = new SmtpClient(host, port)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(user, password)
            };
            using var message = new MailMessage(config["Smtp:From"] ?? user, to, subject, body);
            await client.SendMailAsync(message);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Sending the email failed.");
            return false;
        }
    }
}
