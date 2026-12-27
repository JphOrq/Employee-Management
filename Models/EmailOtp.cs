using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace EmployeeManagement.Models;

// Challenges are local to this application instance and expire on restart.
public sealed class EmailOtp(IMemoryCache cache, IConfiguration configuration, ILogger<EmailOtp> logger)
{
    private readonly object gate = new();
    private readonly IConfigurationSection settings = configuration.GetSection("EmailOtp");
    public bool Enabled => settings.GetValue<bool>("Enabled");

    public record Login(string UserId, string Stamp, bool RememberMe, string ReturnUrl);
    private record Challenge(Login Login, string Token, string Code, DateTimeOffset Expires)
    {
        public int Attempts { get; set; }
    }

    public int CooldownMilliseconds(string userId)
    {
        if (!cache.TryGetValue<DateTimeOffset>(("otp-delay", userId), out var until)) return 0;
        return Math.Max(0, (int)Math.Ceiling((until - DateTimeOffset.UtcNow).TotalMilliseconds));
    }

    public async Task<string> SendAsync(Login login, string email, string username)
    {
        var sender = settings["User"];
        var password = settings["Password"];
        if (string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogError("EmailOtp sender or password missing.");
            return null;
        }

        var key = ("otp", login.UserId);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var code = RandomNumberGenerator.GetInt32(1000000).ToString("D6");
        lock (gate)
        {
            var cooldown = ("otp-delay", login.UserId);
            if (cache.TryGetValue(cooldown, out _)) return null;
            var until = DateTimeOffset.UtcNow.AddMinutes(1);
            cache.Set(cooldown, until, until);
            var expires = DateTimeOffset.UtcNow.AddMinutes(5);
            cache.Set(key, new Challenge(login, token, code, expires), expires);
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
            using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(30));
            await client.SendMailAsync(message, timeout.Token);
            return token;
        }
        catch (Exception ex) when (ex is SmtpException or FormatException or ArgumentException
            or InvalidOperationException or OperationCanceledException)
        {
            logger.LogWarning("OTP email failed ({ErrorType}, {Status}).", ex.GetType().Name,
                (ex as SmtpException)?.StatusCode);
            return null;
        }
    }

    public const int MaxAttempts = 5;

    public (int AttemptsLeft, int MillisecondsLeft)? Status(string userId, string token)
    {
        lock (gate)
        {
            if (!cache.TryGetValue<Challenge>(("otp", userId), out var challenge) || challenge.Token != token)
                return null;
            var ms = (int)(challenge.Expires - DateTimeOffset.UtcNow).TotalMilliseconds;
            return ms > 0 ? (MaxAttempts - challenge.Attempts, ms) : null;
        }
    }

    public Login Consume(string userId, string token, string code, out int? remaining)
    {
        remaining = null;
        lock (gate)
        {
            var key = ("otp", userId);
            if (!cache.TryGetValue<Challenge>(key, out var challenge) || challenge.Token != token)
                return null;

            if (challenge.Code == code)
            {
                cache.Remove(key);
                return challenge.Login;
            }

            remaining = MaxAttempts - ++challenge.Attempts;
            if (remaining == 0) cache.Remove(key);
            return null;
        }
    }
}
