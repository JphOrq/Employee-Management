using EmployeeManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EmployeeManagement.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<IdentityUser> userManager;
        private readonly SignInManager<IdentityUser> signInManager;

        public AccountController(UserManager<IdentityUser> userManager,
                                 SignInManager<IdentityUser> signInManager)
        {
            this.userManager = userManager;
            this.signInManager = signInManager;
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
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var first = UserNamePart(model.FirstName);
            var surname = UserNamePart(model.Surname);
            if (first.Length == 0)
                ModelState.AddModelError(nameof(model.FirstName), "Enter a first name containing letters.");
            if (surname.Length == 0)
                ModelState.AddModelError(nameof(model.Surname), "Enter a last name containing letters.");
            if (!ModelState.IsValid) return View(model);

            var stem = $"{first[0]}{surname}";
            for (var attempt = 0; attempt < 15; attempt++)
            {
                var candidate = attempt switch
                {
                    0 => stem,
                    < 10 => $"{stem}{attempt}",
                    _ => $"{stem}{System.Random.Shared.Next(10000, 100000)}"
                };
                if (await userManager.FindByNameAsync(candidate) != null) continue;

                var user = new IdentityUser { UserName = candidate, Email = model.Email };
                IdentityResult result;
                try
                {
                    result = await userManager.CreateAsync(user, model.Password);
                }
                catch (DbUpdateException ex) when (ex.InnerException is SqlException sql
                    && sql.Number is 2601 or 2627 && sql.Message.Contains("UserNameIndex"))
                {
                    // A simultaneous registration claimed this username after validation.
                    foreach (var entry in ex.Entries) entry.State = EntityState.Detached;
                    continue;
                }

                if (result.Succeeded)
                {
                    await signInManager.SignInAsync(user, isPersistent: false);
                    TempData["RegisteredUserName"] = user.UserName;
                    return RedirectToAction("Index", "Home");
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

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var result = await signInManager.PasswordSignInAsync(
                model.UserName.Trim(),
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
