using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchemaGuard.Api.Auth;

namespace SchemaGuard.Api.Controllers;

public sealed class AuthController : Controller
{
    private readonly DashboardAuthService _authService;
    private readonly IWebHostEnvironment _environment;

    public AuthController(
        DashboardAuthService authService,
        IWebHostEnvironment environment)
    {
        _authService = authService;
        _environment = environment;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");

        if (!_environment.IsDevelopment())
        {
            return Challenge(new AuthenticationProperties
            {
                RedirectUri = Url.IsLocalUrl(returnUrl)
                    ? returnUrl
                    : Url.Action("Index", "Dashboard")
            });
        }

        ViewBag.ReturnUrl = returnUrl;
        ViewBag.IsDevelopment = _environment.IsDevelopment();
        ViewBag.DemoUsers = _environment.IsDevelopment()
            ? _authService.GetUsers()
            : null;
        return View();
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        string username,
        string password,
        string? returnUrl)
    {
        if (!_environment.IsDevelopment())
            return Forbid();

        var user = _authService.Validate(username, password);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            ViewBag.ReturnUrl = returnUrl;
            ViewBag.IsDevelopment = _environment.IsDevelopment();
            ViewBag.DemoUsers = _environment.IsDevelopment()
                ? _authService.GetUsers()
                : null;
            return View();
        }

        var identity = new ClaimsIdentity(
            _authService.BuildClaims(user),
            CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = true
            });

        if (!string.IsNullOrWhiteSpace(returnUrl) &&
            Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
        => View();
}
