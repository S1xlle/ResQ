using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.DTOs.Auth;
using ResQ.Web.Services;

namespace ResQ.Web.Controllers;

public class LoginVm
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public class RegisterVm
{
    [Required, MaxLength(100), Display(Name = "Full name")] public string FullName { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, MinLength(8), DataType(DataType.Password)] public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), DataType(DataType.Password), Display(Name = "Confirm password")] public string ConfirmPassword { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public class ProfileVm
{
    public string Email { get; set; } = "";
    public IList<string> Roles { get; set; } = new List<string>();
    [Required, MaxLength(100), Display(Name = "Full name")] public string FullName { get; set; } = "";
    [Phone, MaxLength(20), Display(Name = "Phone number")] public string? PhoneNumber { get; set; }
}

public class ChangePasswordVm
{
    [Required, DataType(DataType.Password), Display(Name = "Current password")] public string CurrentPassword { get; set; } = "";
    [Required, MinLength(8), DataType(DataType.Password), Display(Name = "New password")] public string NewPassword { get; set; } = "";
    [Required, Compare(nameof(NewPassword)), DataType(DataType.Password), Display(Name = "Confirm new password")] public string ConfirmPassword { get; set; } = "";
}

public class AccountController : Controller
{
    private readonly ApiClient _api;
    public AccountController(ApiClient api) => _api = api;

    [HttpGet]
    public IActionResult Login(string? returnUrl) => View(new LoginVm { ReturnUrl = returnUrl });

    [HttpPost]
    public async Task<IActionResult> Login(LoginVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var result = await _api.PostAnonymousAsync<AuthResponse>("api/auth/login", new { vm.Email, vm.Password });
        if (!result.Ok) { ModelState.AddModelError("", result.Error ?? "Login failed."); return View(vm); }

        await SignInAsync(result.Data!);
        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl)) return Redirect(vm.ReturnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register(string? returnUrl) => View(new RegisterVm { ReturnUrl = returnUrl });

    [HttpPost]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var result = await _api.PostAnonymousAsync<AuthResponse>("api/auth/register", new { vm.FullName, vm.Email, vm.Password });
        if (!result.Ok) { ModelState.AddModelError("", result.Error ?? "Registration failed."); return View(vm); }

        await SignInAsync(result.Data!);
        TempData["Success"] = "Welcome to ResQ! Your account is ready.";
        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl)) return Redirect(vm.ReturnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        var refresh = await HttpContext.GetTokenAsync("refresh_token");
        if (refresh is not null) await _api.PostAsync<object>("api/auth/logout", new { refreshToken = refresh });
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Profile()
    {
        var p = await _api.GetAsync<ProfileResponse>("api/auth/profile");
        if (!p.Ok) return RedirectToAction(nameof(Login));
        return View(new ProfileVm { Email = p.Data!.Email, FullName = p.Data.FullName, Roles = p.Data.Roles });
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Profile(ProfileVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var r = await _api.PutAsync<ProfileResponse>("api/auth/profile", new { vm.FullName, vm.PhoneNumber });
        if (!r.Ok) { ModelState.AddModelError("", r.Error!); return View(vm); }
        TempData["Success"] = "Profile saved.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    [Authorize]
    public IActionResult ChangePassword() => View(new ChangePasswordVm());

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var r = await _api.PostAsync<object>("api/auth/change-password", new { vm.CurrentPassword, vm.NewPassword });
        if (!r.Ok) { ModelState.AddModelError("", r.Error!); return View(vm); }
        TempData["Success"] = "Password changed.";
        return RedirectToAction(nameof(Profile));
    }

    // Short-lived token for the live notifications (SignalR) in the browser. Same-site only.
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> HubToken() => Json(new { token = await _api.GetAccessTokenAsync() });

    public IActionResult Denied() => View();

    private async Task SignInAsync(AuthResponse auth)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, auth.FullName),
            new(ClaimTypes.Email, auth.Email),
        };
        claims.AddRange(auth.Roles.Select(r => new Claim(ClaimTypes.Role, r)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        var props = new AuthenticationProperties { IsPersistent = true };
        ApiClient.StoreTokens(props, auth);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, props);
    }
}
