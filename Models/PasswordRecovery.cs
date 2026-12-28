using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace EmployeeManagement.Models;

// Keep recovery challenges separate from sign-in codes and never send Identity tokens to the browser.
public sealed class PasswordRecovery(IMemoryCache cache, IServiceScopeFactory scopes,
    IPasswordResetMailSender mail, ILogger<PasswordRecovery> logger) : BackgroundService
{
    private readonly object gate = new();
    private readonly Channel<Request> queue = Channel.CreateBounded<Request>(32);
    private record Request(string Username, string Token);
    public record Ticket(string UserId, string Email, string ResetToken);

    private sealed class Challenge(string username)
    {
        public string Username { get; } = username;
        public DateTimeOffset Expires { get; } = DateTimeOffset.UtcNow.AddMinutes(EmailOtp.LifetimeMinutes);
        public int Remaining { get; set; } = EmailOtp.MaxAttempts;
        public byte[] Hash { get; set; }
        public Ticket Ticket { get; set; }
    }

    public string Start(string normalizedName, string ip, string currentToken)
    {
        lock (gate)
        {
            var cooldown = ("reset-delay", normalizedName);
            if (cache.TryGetValue(cooldown, out _))
            {
                var current = Find(currentToken);
                return current is { Remaining: > 0 } && current.Username == normalizedName ? currentToken : null;
            }

            var ipKey = ("reset-ip", ip);
            var requests = cache.Get<int>(ipKey);
            if (requests >= 10) return null;

            var token = OtpCode.NewToken();
            var challenge = new Challenge(normalizedName);
            cache.Set(("reset-code", token), challenge, challenge.Expires);
            if (!queue.Writer.TryWrite(new Request(normalizedName, token)))
            {
                cache.Remove(("reset-code", token));
                return null;
            }

            // Invalidate this browser's previous code when it requests another.
            if (currentToken != null) cache.Remove(("reset-code", currentToken));
            cache.Set(cooldown, true, TimeSpan.FromMinutes(1));
            cache.Set(ipKey, requests + 1, TimeSpan.FromMinutes(10));
            return token;
        }
    }

    // Queue the lookup and SMTP delivery so the HTTP response does not reveal which usernames exist.
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await SendAsync(request);
            }
            catch (Exception ex)
            {
                logger.LogError("Password recovery delivery failed ({ErrorType}).", ex.GetType().Name);
            }
        }
    }

    private async Task SendAsync(Request request)
    {
        var challenge = Find(request.Token);
        if (challenge == null) return;

        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = await users.FindByNameAsync(request.Username);
        if (user == null || string.IsNullOrWhiteSpace(user.Email)) return;

        var ticket = new Ticket(user.Id, user.Email, await users.GeneratePasswordResetTokenAsync(user));
        var code = OtpCode.Generate();
        if (!await mail.SendResetCodeAsync(user.Email, user.UserName, code)) return;
        lock (gate)
        {
            challenge.Hash = OtpCode.Hash(request.Token, code);
            challenge.Ticket = ticket;
        }
    }

    private Challenge Find(string token) =>
        token == null ? null : cache.Get<Challenge>(("reset-code", token));

    public (int Remaining, int MillisecondsLeft)? Status(string token)
    {
        lock (gate)
        {
            var challenge = Find(token);
            if (challenge == null) return null;
            var ms = (int)(challenge.Expires - DateTimeOffset.UtcNow).TotalMilliseconds;
            return ms > 0 ? (challenge.Remaining, ms) : null;
        }
    }

    public string Verify(string token, string code)
    {
        lock (gate)
        {
            var challenge = Find(token);
            if (challenge == null || challenge.Remaining == 0) return null;
            if (challenge.Ticket == null || !OtpCode.Matches(challenge.Hash, token, code))
            {
                challenge.Remaining--;
                return null;
            }

            cache.Remove(("reset-code", token));
            var grant = OtpCode.NewToken();
            cache.Set(("reset-grant", grant), challenge.Ticket, TimeSpan.FromMinutes(5));
            return grant;
        }
    }

    public Ticket GetTicket(string grant) => grant == null ? null : cache.Get<Ticket>(("reset-grant", grant));
    public void Finish(string grant) => cache.Remove(("reset-grant", grant));
}
