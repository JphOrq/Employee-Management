using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;

namespace EmployeeManagement.Models;

public interface IOtpMailSender
{
    Task<bool> SendAsync(string email, string username, string code);
}

public sealed class SmtpOtpMailSender(IConfiguration configuration, ILogger<SmtpOtpMailSender> logger) : IOtpMailSender
{
    public async Task<bool> SendAsync(string email, string username, string code)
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
            using var message = new MailMessage
            {
                From = new MailAddress(sender, settings["FromName"]),
                Subject = "Employee Management sign-in code",
                Body = $"Your sign-in code for {username} is {code}. It expires in five minutes. Do not share it."
            };
            message.To.Add(new MailAddress(email));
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
