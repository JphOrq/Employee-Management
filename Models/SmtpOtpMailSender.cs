using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace EmployeeManagement.Models;

public interface IOtpMailSender
{
    Task<bool> SendAsync(string email, string username, string code);
}

public interface IPasswordResetMailSender
{
    Task<bool> SendResetCodeAsync(string email, string username, string code);
}

public sealed class SmtpOtpMailSender(IConfiguration configuration, ILogger<SmtpOtpMailSender> logger)
    : IOtpMailSender, IPasswordResetMailSender
{
    public static MailMessage CreateMessage(string sender, string fromName, string email, string username,
        string code, bool passwordReset = false)
    {
        var from = new MailAddress(sender, fromName);
        var to = new MailAddress(email);
        var template = passwordReset ? OtpEmailTemplate.PasswordReset : OtpEmailTemplate.SignIn;
        var message = new MailMessage(from, to)
        {
            Subject = template.Subject,
            BodyEncoding = Encoding.UTF8,
            Body = template.RenderText(username, code)
        };
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
            template.RenderHtml(username, code), Encoding.UTF8, MediaTypeNames.Text.Html));
        return message;
    }

    public Task<bool> SendAsync(string email, string username, string code) =>
        SendMessageAsync(email, username, code, passwordReset: false);

    public Task<bool> SendResetCodeAsync(string email, string username, string code) =>
        SendMessageAsync(email, username, code, passwordReset: true);

    private async Task<bool> SendMessageAsync(string email, string username, string code, bool passwordReset)
    {
        var settings = configuration.GetSection("EmailOtp");
        var sender = settings["User"];
        var password = settings["Password"];
        if (string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogError("EmailOtp sender or password missing.");
            return false;
        }

        try
        {
            using var message = CreateMessage(sender, settings["FromName"], email, username, code, passwordReset);
            using var client = new SmtpClient(settings["Host"], settings.GetValue<int>("Port"))
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(sender, password)
            };
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await client.SendMailAsync(message, timeout.Token);
            return true;
        }
        catch (Exception ex) when (ex is SmtpException or FormatException or ArgumentException
            or InvalidOperationException or OperationCanceledException)
        {
            logger.LogWarning("OTP email failed ({ErrorType}, {Status}).", ex.GetType().Name,
                (ex as SmtpException)?.StatusCode);
            return false;
        }
    }
}
