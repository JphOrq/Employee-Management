using EmployeeManagement.ViewModels;
using EmployeeManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace EmployeeManagement.Controllers
{
    public partial class AccountController : Controller
    {
        private readonly UserManager<IdentityUser> userManager;
        private readonly SignInManager<IdentityUser> signInManager;
        private readonly EmailOtp emailOtp;
        private readonly PasswordRecovery recovery;

        public AccountController(UserManager<IdentityUser> userManager,
                                 SignInManager<IdentityUser> signInManager, EmailOtp emailOtp,
                                 PasswordRecovery recovery)
        {
            this.userManager = userManager;
            this.signInManager = signInManager;
            this.emailOtp = emailOtp;
            this.recovery = recovery;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model, [FromServices] NewEmployeeDB db)
        {
            if (!ModelState.IsValid) return View(model);

            var givenNames = model.FirstName
                .Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries)
                .Select(UserNamePart)
                .Where(part => part.Length > 0)
                .ToArray();
            var surname = UserNamePart(model.Surname);
            if (givenNames.Length == 0)
                ModelState.AddModelError(nameof(model.FirstName), "Enter a first name containing letters.");
            if (surname.Length == 0)
                ModelState.AddModelError(nameof(model.Surname), "Enter a last name containing letters.");
            if (!ModelState.IsValid) return View(model);

            var stem = string.Concat(givenNames.Select(part => part[0])) + surname;
            var fullName = string.Join(" ", givenNames) + "|" + surname;
            var nameHash = System.Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fullName)));
            var email = model.Email.Trim();
            var normalizedEmail = userManager.NormalizeEmail(email);
            if (await HasDuplicateRegistrationAsync(normalizedEmail, nameHash, stem))
                return View(model);

            for (var attempt = 0; attempt < 15; attempt++)
            {
                var candidate = attempt switch
                {
                    0 => stem,
                    < 10 => $"{stem}{attempt}",
                    _ => $"{stem}{System.Random.Shared.Next(10000, 100000)}"
                };
                if (await userManager.FindByNameAsync(candidate) != null) continue;

                var user = new IdentityUser { UserName = candidate, Email = email };
                db.Entry(user).Property<string>(NewEmployeeDB.RegistrationNameHash).CurrentValue = nameHash;
                IdentityResult result;
                try
                {
                    result = await userManager.CreateAsync(user, model.Password);
                }
                catch (DbUpdateException ex) when (ex.InnerException is SqlException sql
                    && sql.Number is 2601 or 2627
                    && (sql.Message.Contains("UserNameIndex") || sql.Message.Contains(NewEmployeeDB.RegistrationIndex)))
                {
                    // A concurrent registration may have taken the username or the name/email pair.
                    foreach (var entry in ex.Entries) entry.State = EntityState.Detached;
                    if (await HasDuplicateRegistrationAsync(normalizedEmail, nameHash, stem))
                        return View(model);
                    continue;
                }

                if (result.Succeeded)
                {
                    TempData["RegisteredUserName"] = user.UserName;
                    return RedirectToAction(nameof(Login));
                }

                if (result.Errors.All(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName)))
                    continue;

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("", error.Description);
                }
                return View(model);
            }

            ModelState.AddModelError("", "Couldn't assign a unique username. Please try again.");
            return View(model);
        }

        private async Task<bool> HasDuplicateRegistrationAsync(string normalizedEmail, string nameHash, string stem)
        {
            var normalizedStem = userManager.NormalizeName(stem);
            var matches = await userManager.Users
                .Where(u => u.NormalizedEmail == normalizedEmail)
                .Select(u => new { u.NormalizedUserName, NameHash = EF.Property<string>(u, NewEmployeeDB.RegistrationNameHash) })
                .Where(u => u.NameHash == nameHash || (u.NameHash == null && u.NormalizedUserName.StartsWith(normalizedStem)))
                .ToListAsync();

            // Older records only have the generated username, optionally followed by digits.
            var duplicate = matches.Any(u => u.NameHash != null ||
                u.NormalizedUserName.Skip(normalizedStem.Length).All(char.IsAsciiDigit));
            if (!duplicate) return false;

            ModelState.AddModelError(nameof(RegisterViewModel.Email),
                "This name and email address are already registered.");
            return true;
        }

        private static string UserNamePart(string name)
        {
            var letters = name.Normalize(NormalizationForm.FormD).ToLowerInvariant()
                .Where(char.IsAsciiLetter).ToArray();
            if (letters.Length > 0) return new string(letters);

            // Identity's default username alphabet is ASCII.
            return string.Concat(name.EnumerateRunes().Where(Rune.IsLetter)
                .Take(12).Select(letter => $"u{letter.Value:x}"));
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToLocal(returnUrl);
            }

            var model = new LoginViewModel { ReturnUrl = returnUrl };
            if (ReadUserId("OtpUser") is string pendingId && HasActiveCode(pendingId))
                ViewData["CanResumeOtp"] = true;
            if (ReadUserId("RetryUserId") is string id && emailOtp.CooldownMilliseconds(id, ClientIp) is > 0 and var ms)
            {
                model.UserName = TempData.Peek("RetryUsername") as string;
                model.RememberMe = TempData.Peek("RetryRemember") is true;
                ViewData["RetryMilliseconds"] = ms;
                ViewData["DeliveryFailed"] = TempData.Peek("RetryDeliveryFailed") is true;
            }
            else
            {
                ClearLoginRetry();
            }
            return View(model);
        }

        private void ClearLoginRetry()
        {
            TempData.Remove("RetryUserId");
            TempData.Remove("RetryUsername");
            TempData.Remove("RetryRemember");
            TempData.Remove("RetryDeliveryFailed");
        }

        // Cookie TempData can deserialize an Identity ID string as a Guid after a redirect.
        private string ReadUserId(string key) => TempData.Peek(key) switch
        {
            string id => id,
            System.Guid id => id.ToString("D"),
            _ => null
        };

        private string ClientIp
        {
            get
            {
                var address = HttpContext.Connection.RemoteIpAddress;
                return address?.IsIPv4MappedToIPv6 == true ? address.MapToIPv4().ToString() : address?.ToString();
            }
        }

        private bool HasActiveCode(string userId) =>
            ReadUserId("OtpUser") == userId &&
            TempData.Peek("OtpToken") is string token &&
            emailOtp.Status(userId, token, ClientIp) != null;

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            ClearLoginRetry();
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await userManager.FindByNameAsync(model.UserName.Trim());
            if (user == null)
            {
                ModelState.AddModelError("", "Invalid username or password.");
                return View(model);
            }
            if (!await userManager.Users
                .AnyAsync(u => u.Id == user.Id && EF.Property<byte>(u, "2FA") == 0))
            {
                var check = await signInManager.CheckPasswordSignInAsync(user, model.Password, true);
                if (!check.Succeeded || user.TwoFactorEnabled)
                {
                    ModelState.AddModelError("", check.IsLockedOut
                        ? "This account is temporarily locked. Try again later."
                        : "Invalid username or password.");
                    return View(model);
                }

                var ip = ClientIp;
                if (await DailyOtpVerification.IsVerifiedAsync(userManager, user, ip, emailOtp.Today))
                {
                    await signInManager.SignInAsync(user, model.RememberMe);
                    return RedirectToLocal(model.ReturnUrl);
                }

                if (!emailOtp.Enabled)
                {
                    ModelState.AddModelError("", "Email verification is unavailable. Please contact your administrator.");
                    return View(model);
                }
                var coolingDown = emailOtp.CooldownMilliseconds(user.Id, ip) > 0;
                if (coolingDown && HasActiveCode(user.Id))
                    return RedirectToAction(nameof(VerifyOtp));

                var pending = new EmailOtp.Login(user.Id, user.SecurityStamp, model.RememberMe, model.ReturnUrl, ip);
                var delivery = await emailOtp.SendAsync(pending, user.Email, user.UserName);
                if (delivery == null)
                {
                    if (emailOtp.CooldownMilliseconds(user.Id, ip) > 0)
                    {
                        TempData["RetryUserId"] = user.Id;
                        TempData["RetryUsername"] = user.UserName;
                        TempData["RetryRemember"] = model.RememberMe;
                        TempData["RetryDeliveryFailed"] = !coolingDown;
                        return RedirectToAction(nameof(Login), new { returnUrl = model.ReturnUrl });
                    }
                    ModelState.AddModelError("", "Email verification is unavailable. Please contact your administrator.");
                    return View(model);
                }
                if (!await RecordOtpDeliveryAsync(user.Id, delivery, HttpContext.Connection.RemoteIpAddress))
                {
                    ModelState.AddModelError("", "Unable to complete sign-in. Please try again.");
                    return View(model);
                }

                TempData["OtpUser"] = user.Id;
                TempData["OtpToken"] = delivery.Token;
                return RedirectToAction(nameof(VerifyOtp));
            }

            var result = await signInManager.PasswordSignInAsync(
                user,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                return RedirectToLocal(model.ReturnUrl);
            }

            ModelState.AddModelError(
                string.Empty,
                result.IsLockedOut
                    ? "This account is temporarily locked. Try again later."
                    : "Invalid username or password.");

            return View(model);
        }

        private async Task<bool> RecordOtpDeliveryAsync(string userId, EmailOtp.Delivery delivery, IPAddress address)
        {
            var account = userManager.Users.Where(u => u.Id == userId);
            // Re-read the history if another request changed it between the read and write.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var previous = await account.Select(u => EF.Property<string>(u, "ip_address")).SingleOrDefaultAsync();
                var history = RecentIpAddresses(previous, address);
                var updated = await account.Where(u => EF.Property<string>(u, "ip_address") == previous)
                    .ExecuteUpdateAsync(fields => fields
                        .SetProperty(u => EF.Property<string>(u, "generated_otp"), delivery.CodeHash)
                        .SetProperty(u => EF.Property<string>(u, "ip_address"), history)
                        .SetProperty(u => EF.Property<System.DateTime?>(u, "ip_created"), delivery.SentAt.DateTime)
                        .SetProperty(u => EF.Property<System.DateTime?>(u, "otp_expires"), delivery.ExpiresAt.DateTime));
                if (updated == 1) return true;
            }
            return false;
        }

        private static string RecentIpAddresses(string previous, IPAddress current)
        {
            if (current == null) return previous;

            const int limit = 5;
            var addresses = new List<IPAddress>();
            void AddLatest(IPAddress address)
            {
                if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
                addresses.Remove(address);
                addresses.Add(address);
            }

            foreach (var item in (previous ?? string.Empty).Split(','))
            {
                if (IPAddress.TryParse(item.Trim(), out var address)) AddLatest(address);
            }
            AddLatest(current);
            return string.Join(",", addresses.TakeLast(limit));
        }

        [HttpGet, AllowAnonymous]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult VerifyOtp()
        {
            if (ReadUserId("OtpUser") is string id && TempData.Peek("OtpToken") is string token
                && emailOtp.Status(id, token, ClientIp) is { } status)
            {
                ViewData["MillisecondsLeft"] = status.MillisecondsLeft;
                if (status.AttemptsLeft < EmailOtp.MaxAttempts)
                    ViewData["AttemptsLeft"] = status.AttemptsLeft;
            }
            else
            {
                ViewData["AttemptsLeft"] = TempData["OtpExhausted"] is true ? 0 : -1;
            }
            return View();
        }

        [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyOtp([FromForm] string[] code)
        {
            if (ReadUserId("OtpUser") is not string id || TempData.Peek("OtpToken") is not string token)
                return RedirectToAction(nameof(VerifyOtp));

            var (pending, remaining, completedHash) = emailOtp.Consume(id, token,
                string.Concat(code ?? System.Array.Empty<string>()), ClientIp);
            if (remaining is > 0)
                return RedirectToAction(nameof(VerifyOtp));

            TempData.Remove("OtpUser");
            TempData.Remove("OtpToken");
            if (completedHash == null) return RedirectToAction(nameof(VerifyOtp));

            // A newer send may have replaced this challenge while verification was in progress.
            var cleared = await userManager.Users
                .Where(u => u.Id == id && EF.Property<string>(u, "generated_otp") == completedHash)
                .ExecuteUpdateAsync(fields =>
                {
                    fields.SetProperty(u => EF.Property<string>(u, "generated_otp"), (string)null)
                          .SetProperty(u => EF.Property<System.DateTime?>(u, "otp_expires"), (System.DateTime?)null);
                    if (remaining == 0)
                        fields.SetProperty(u => EF.Property<System.DateTime?>(u, "ip_created"), (System.DateTime?)null);
                });
            if (cleared != 1) return RedirectToAction(nameof(VerifyOtp));
            if (pending == null)
            {
                TempData["OtpExhausted"] = true;
                return RedirectToAction(nameof(VerifyOtp));
            }

            var user = await userManager.FindByIdAsync(pending.UserId);
            if (user == null || user.SecurityStamp != pending.Stamp || user.TwoFactorEnabled ||
                await userManager.IsLockedOutAsync(user) || !await signInManager.CanSignInAsync(user))
                return RedirectToAction(nameof(Login));

            if (!await DailyOtpVerification.RememberAsync(userManager, user, pending.IpAddress, emailOtp.Today))
                return RedirectToAction(nameof(Login));

            await signInManager.SignInAsync(user, pending.RememberMe);
            return RedirectToLocal(pending.ReturnUrl);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();
            return RedirectToAction(nameof(Login));
        }

        private IActionResult RedirectToLocal(string returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction("Index", "Home");
        }
    }
}
