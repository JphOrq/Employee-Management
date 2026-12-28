using Microsoft.AspNetCore.Identity;
using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace EmployeeManagement.Models;

// One Identity token per account holds the Philippine date and fingerprints of verified IPs.
// Users.ip_address tracks sends, which do not prove successful verification.
internal static class DailyOtpVerification
{
    private const string Provider = "EmployeeManagement";
    private const string TokenName = "DailySignInOtp";

    private static string Fingerprint(IdentityUser user, string ip, string date)
    {
        // A password reset rotates the security stamp and invalidates earlier verifications.
        var key = Encoding.UTF8.GetBytes(user.SecurityStamp);
        return Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{date}|{ip}")));
    }

    public static async Task<bool> IsVerifiedAsync(UserManager<IdentityUser> users, IdentityUser user,
        string ip, DateOnly today)
    {
        if (ip == null || string.IsNullOrEmpty(user.SecurityStamp)) return false;
        var date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var value = await users.GetAuthenticationTokenAsync(user, Provider, TokenName);
        return value != null && value.StartsWith(date + ",", StringComparison.Ordinal)
            && value.Split(',').Contains(Fingerprint(user, ip, date));
    }

    public static async Task<bool> RememberAsync(UserManager<IdentityUser> users, IdentityUser user,
        string ip, DateOnly today)
    {
        // A valid code still permits this sign-in if the network address is unavailable.
        if (ip == null || string.IsNullOrEmpty(user.SecurityStamp)) return true;
        var date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var value = await users.GetAuthenticationTokenAsync(user, Provider, TokenName);
        if (value == null || !value.StartsWith(date + ",", StringComparison.Ordinal)) value = date;
        var fingerprint = Fingerprint(user, ip, date);
        if (value.Split(',').Contains(fingerprint)) return true;
        var result = await users.SetAuthenticationTokenAsync(user, Provider, TokenName, value + "," + fingerprint);
        return result.Succeeded;
    }
}
