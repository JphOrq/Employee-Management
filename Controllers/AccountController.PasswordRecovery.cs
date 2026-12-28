using EmployeeManagement.Models;
using EmployeeManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace EmployeeManagement.Controllers;

public partial class AccountController
{
    private const string ResetChallenge = "PasswordResetChallenge";
    private const string ResetGrant = "PasswordResetGrant";

    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPassword() => View();

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public IActionResult ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var token = recovery.Start(userManager.NormalizeName(model.UserName.Trim()), ClientIp,
            TempData.Peek(ResetChallenge) as string);
        if (token == null)
        {
            ModelState.AddModelError("", "Please wait at least one minute between requests. If you've made several requests, try again in 10 minutes.");
            return View(model);
        }

        if (TempData.Peek(ResetGrant) is string oldGrant) recovery.Finish(oldGrant);
        TempData.Remove(ResetGrant);
        TempData[ResetChallenge] = token;
        return RedirectToAction(nameof(VerifyResetCode));
    }

    [HttpGet, AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult VerifyResetCode()
    {
        if (recovery.Status(TempData.Peek(ResetChallenge) as string) is { } status)
        {
            ViewData["MillisecondsLeft"] = status.MillisecondsLeft;
            if (status.Remaining < EmailOtp.MaxAttempts) ViewData["AttemptsLeft"] = status.Remaining;
        }
        else
        {
            ViewData["AttemptsLeft"] = -1;
        }
        return View("VerifyOtp");
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public IActionResult VerifyResetCode([FromForm] string[] code)
    {
        var grant = recovery.Verify(TempData.Peek(ResetChallenge) as string, string.Concat(code ?? Array.Empty<string>()));
        if (grant == null) return RedirectToAction(nameof(VerifyResetCode));

        TempData.Remove(ResetChallenge);
        TempData[ResetGrant] = grant;
        return RedirectToAction(nameof(ResetPassword));
    }

    [HttpGet, AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ResetPassword()
    {
        if (recovery.GetTicket(TempData.Peek(ResetGrant) as string) == null) return RestartRecovery();
        return View();
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        var grant = TempData.Peek(ResetGrant) as string;
        var ticket = recovery.GetTicket(grant);
        if (ticket == null) return RestartRecovery();
        if (!ModelState.IsValid) return View(model);

        var user = await userManager.FindByIdAsync(ticket.UserId);
        if (user == null || user.Email != ticket.Email) return RestartRecovery();

        var result = await userManager.ResetPasswordAsync(user, ticket.ResetToken, model.Password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
                return RestartRecovery();
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(model);
        }

        recovery.Finish(grant);
        TempData.Remove(ResetGrant);
        TempData["PasswordResetSuccess"] = true;
        return RedirectToAction(nameof(Login));
    }

    private IActionResult RestartRecovery()
    {
        if (TempData.Peek(ResetGrant) is string grant) recovery.Finish(grant);
        TempData.Remove(ResetGrant);
        TempData["RecoveryNotice"] = "Please verify your email with a new code before resetting your password.";
        return RedirectToAction(nameof(ForgotPassword));
    }
}
