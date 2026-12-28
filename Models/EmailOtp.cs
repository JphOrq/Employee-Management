using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace EmployeeManagement.Models;

// Challenges are local to this application instance and expire on restart.
public sealed class EmailOtp(IMemoryCache cache, IConfiguration configuration, IOtpMailSender mail,
    TimeProvider timeProvider = null)
{
    public const int LifetimeMinutes = 5;
    private static readonly TimeSpan PhilippineStandardTime = TimeSpan.FromHours(8);
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private DateTimeOffset Now => clock.GetUtcNow().ToOffset(PhilippineStandardTime);
    public DateOnly Today => DateOnly.FromDateTime(Now.DateTime);
    private readonly object gate = new();
    private readonly IConfigurationSection settings = configuration.GetSection("EmailOtp");
    public bool Enabled => settings.GetValue<bool>("Enabled");

    public record Login(string UserId, string Stamp, bool RememberMe, string ReturnUrl, string IpAddress);
    public record Delivery(string Token, string CodeHash, DateTimeOffset SentAt, DateTimeOffset ExpiresAt);
    private record Challenge(Login Login, string Token, byte[] CodeHash, DateTimeOffset Expires)
    {
        public int Attempts { get; set; }
    }

    public int CooldownMilliseconds(string userId, string ipAddress)
    {
        if (!cache.TryGetValue<DateTimeOffset>(("otp-delay", userId, ipAddress, Today), out var until)) return 0;
        return Math.Max(0, (int)Math.Ceiling((until - Now).TotalMilliseconds));
    }

    public async Task<Delivery> SendAsync(Login login, string email, string username)
    {
        lock (gate)
        {
            if (CooldownMilliseconds(login.UserId, login.IpAddress) > 0) return null;
            var cooldown = ("otp-delay", login.UserId, login.IpAddress, Today);
            cache.Set(cooldown, Now.AddMinutes(1), TimeSpan.FromMinutes(1));
        }

        var code = OtpCode.Generate();
        if (!await mail.SendAsync(email, username, code)) return null;

        var token = OtpCode.NewToken();
        var hash = OtpCode.Hash(token, code);
        var sent = Now;
        var expires = sent.AddMinutes(LifetimeMinutes);
        lock (gate)
        {
            cache.Set(("otp", login.UserId), new Challenge(login, token, hash, expires), TimeSpan.FromMinutes(LifetimeMinutes));
        }
        return new Delivery(token, Convert.ToHexString(hash), sent, expires);
    }

    public const int MaxAttempts = 3;

    public (int AttemptsLeft, int MillisecondsLeft)? Status(string userId, string token, string ipAddress)
    {
        lock (gate)
        {
            if (!cache.TryGetValue<Challenge>(("otp", userId), out var challenge) ||
                challenge.Token != token || challenge.Login.IpAddress != ipAddress)
                return null;
            var ms = (int)(challenge.Expires - Now).TotalMilliseconds;
            return ms > 0 ? (MaxAttempts - challenge.Attempts, ms) : null;
        }
    }

    public (Login Pending, int? AttemptsLeft, string CompletedHash) Consume(string userId, string token, string code, string ipAddress)
    {
        lock (gate)
        {
            var key = ("otp", userId);
            if (!cache.TryGetValue<Challenge>(key, out var challenge) || challenge.Token != token ||
                challenge.Login.IpAddress != ipAddress || challenge.Expires <= Now)
                return default;

            var valid = OtpCode.Matches(challenge.CodeHash, token, code);
            if (!valid && ++challenge.Attempts < MaxAttempts)
                return (null, MaxAttempts - challenge.Attempts, null);

            cache.Remove(key);
            return (valid ? challenge.Login : null, valid ? null : 0, Convert.ToHexString(challenge.CodeHash));
        }
    }
}

internal static class OtpCode
{
    public static string Generate() => RandomNumberGenerator.GetInt32(1000000).ToString("D6");
    public static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    // The per-send random key is kept out of the Users table.
    public static byte[] Hash(string token, string code) =>
        HMACSHA256.HashData(Convert.FromHexString(token), Encoding.UTF8.GetBytes(code));

    public static bool Matches(byte[] hash, string token, string code) =>
        code?.Length == 6 && CryptographicOperations.FixedTimeEquals(hash, Hash(token, code));
}
