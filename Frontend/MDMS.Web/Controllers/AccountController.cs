using MDMS.Web.ViewModels.Account;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

public sealed class AccountController : Controller
{
    [HttpGet("/login")]
    public IActionResult Login() => View("~/Views/Account/Login.cshtml", new LoginViewModel());

    [HttpPost("/login")]
    [ValidateAntiForgeryToken]
    public IActionResult Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View("~/Views/Account/Login.cshtml", model);
        }

        ViewData["LocalValidationNotice"] = "Local validation passed. Authentication arrives in Phase 2; no sign-in occurred.";
        return View("~/Views/Account/Login.cshtml", model);
    }

    [HttpGet("/forgot-password")]
    public IActionResult ForgotPassword() => View("~/Views/Account/ForgotPassword.cshtml", new ForgotPasswordViewModel());

    [HttpPost("/forgot-password")]
    [ValidateAntiForgeryToken]
    public IActionResult ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View("~/Views/Account/ForgotPassword.cshtml", model);
        }

        return RedirectToAction(nameof(CheckEmail));
    }

    [HttpGet("/check-email")]
    public IActionResult CheckEmail() => View("~/Views/Account/CheckEmail.cshtml");

    [HttpGet("/reset-password/{token}")]
    public IActionResult ResetPassword(string token) =>
        View("~/Views/Account/ResetPassword.cshtml", new ResetPasswordViewModel { Token = token });

    [HttpPost("/reset-password/{token}")]
    [ValidateAntiForgeryToken]
    public IActionResult ResetPassword(string token, ResetPasswordViewModel model)
    {
        model.Token = token;
        if (!ModelState.IsValid)
        {
            return View("~/Views/Account/ResetPassword.cshtml", model);
        }

        return RedirectToAction(nameof(PasswordUpdated));
    }

    [HttpGet("/password-updated")]
    public IActionResult PasswordUpdated() => View("~/Views/Account/PasswordUpdated.cshtml");

    [HttpPost("/logout")]
    [ValidateAntiForgeryToken]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(Services.DevContext.DevContext.CookieName);
        return Redirect("/login");
    }

    [HttpGet("/logout")]
    public IActionResult LogoutGet()
    {
        Response.Cookies.Delete(Services.DevContext.DevContext.CookieName);
        return Redirect("/login");
    }
}
