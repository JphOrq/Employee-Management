using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace EmployeeManagement.Models;

// Challenges are local to this application instance and expire on restart.
public sealed class EmailOtp(IMemoryCache cache, IConfiguration configuration, IOtpMailSender mail)
{
    private static readonly TimeSpan PhilippineStandardTime = TimeSpan.FromHours(8);
    private readonly object gate = new();
    private readonly IConfigurationSection settings = configuration.GetSection("EmailOtp");
    public bool Enabled => settings.GetValue<bool>("Enabled");

    public record Login(string UserId, string Stamp, bool RememberMe, string ReturnUrl);
    public record Delivery(string Token, string CodeHash, DateTimeOffset SentAt, DateTimeOffset ExpiresAt);
    private record Challenge(Login Login, string Token, byte[] CodeHash, DateTimeOffset Expires)
    {
        public int Attempts { get; set; }
    }

    public int CooldownMilliseconds(string userId)
    {
        if (!cache.TryGetValue<DateTimeOffset>(("otp-delay", userId), out var until)) return 0;
        return Math.Max(0, (int)Math.Ceiling((until - DateTimeOffset.UtcNow).TotalMilliseconds));
    }

    // The per-send random key is kept out of the Users table.
    private static byte[] HashCode(string token, string code) =>
        HMACSHA256.HashData(Convert.FromHexString(token), Encoding.UTF8.GetBytes(code));

    public async Task<Delivery> SendAsync(Login login, string email, string username)
    {
        lock (gate)
        {
            var cooldown = ("otp-delay", login.UserId);
            if (cache.TryGetValue(cooldown, out _)) return null;
            var until = DateTimeOffset.UtcNow.AddMinutes(1);
            cache.Set(cooldown, until, until);
        }

        var code = RandomNumberGenerator.GetInt32(1000000).ToString("D6");
        if (!await mail.SendAsync(email, username, code)) return null;

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var hash = HashCode(token, code);
        var sent = DateTimeOffset.UtcNow.ToOffset(PhilippineStandardTime);
        var expires = sent.AddMinutes(5);
        lock (gate)
        {
            cache.Set(("otp", login.UserId), new Challenge(login, token, hash, expires), expires);
        }
        return new Delivery(token, Convert.ToHexString(hash), sent, expires);
    }

    public const int MaxAttempts = 3;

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

    public (Login Pending, int? AttemptsLeft, string CompletedHash) Consume(string userId, string token, string code)
    {
        lock (gate)
        {
            var key = ("otp", userId);
            if (!cache.TryGetValue<Challenge>(key, out var challenge) || challenge.Token != token)
                return default;

            var valid = code?.Length == 6 && CryptographicOperations.FixedTimeEquals(challenge.CodeHash, HashCode(token, code));
            if (!valid && ++challenge.Attempts < MaxAttempts)
                return (null, MaxAttempts - challenge.Attempts, null);

            cache.Remove(key);
            return (valid ? challenge.Login : null, valid ? null : 0, Convert.ToHexString(challenge.CodeHash));
        }
    }
}
