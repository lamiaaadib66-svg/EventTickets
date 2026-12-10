using System.Security.Claims;
using EventTickets.Core.Models;
using EventTickets.Core.Services;
using EventTickets.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTickets.Web.Controllers;

public class AccountController(AuthService auth) : Controller
{
    private async Task SignInAsync(Customer c)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, c.Id.ToString()),
            new(ClaimTypes.Name, c.FullName),
            new(ClaimTypes.Email, c.Email)
        };
        var id = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(id));
    }

    [HttpGet] public IActionResult Register() => View(new RegisterVm());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        try
        {
            var c = await auth.RegisterCustomerAsync(vm.FirstName, vm.LastName, vm.Email, vm.Phone, vm.Password);
            await SignInAsync(c);
            return RedirectToAction("Index", "Events");
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(vm.Email), ex.Message);
            return View(vm);
        }
    }

    [HttpGet] public IActionResult Login(string? returnUrl = null) => View(new LoginVm { ReturnUrl = returnUrl });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var c = await auth.LoginCustomerAsync(vm.Email, vm.Password);
        if (c == null)
        {
            ModelState.AddModelError("", "E-mail ou mot de passe incorrect.");
            return View(vm);
        }
        await SignInAsync(c);
        return !string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl) ? Redirect(vm.ReturnUrl) : RedirectToAction("Index", "Events");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Events");
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> Profile()
    {
        var c = await auth.GetCustomerAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!));
        if (c == null) return RedirectToAction(nameof(Login));
        return View(new ProfileVm { FirstName = c.FirstName, LastName = c.LastName, Phone = c.Phone, Email = c.Email });
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        await auth.UpdateProfileAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), vm.FirstName, vm.LastName, vm.Phone);
        TempData["Success"] = "Profil enregistré.";
        return RedirectToAction(nameof(Profile));
    }
}
