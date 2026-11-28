using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using School.Web.Data;
using School.Web.Models;

namespace School.Web.Controllers;

public class AccountController(SchoolDbContext db, IPasswordHasher<User> hasher, IConfiguration config) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        ViewBag.Demo = config.GetValue<bool>("Demo:Enabled");
        return View(new LoginForm { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Login(LoginForm f)
    {
        ViewBag.Demo = config.GetValue<bool>("Demo:Enabled");
        if (!ModelState.IsValid) return View(f);
        var normalized = f.Login.Trim().ToUpperInvariant();
        var u = await db.Users.SingleOrDefaultAsync(x => x.NormalizedLogin == normalized);
        // Verify even an unknown login to reduce differences in response time.
        var fallback = new User();
        var dummyHash = "AQAAAAIAAYagAAAAEIQmZLQ1WmAcKcyhmyRCE4BNHQWJhL8pWkERLkAD6P4qE0G5lbnkax7RKuBpj6QVRw==";
        var result = hasher.VerifyHashedPassword(u ?? fallback, u?.PasswordHash ?? dummyHash, f.Password);
        if (u == null || !u.IsActive || u.LockoutUntilUtc > DateTime.UtcNow || result == PasswordVerificationResult.Failed)
        {
            if (u is { IsActive: true } && !(u.LockoutUntilUtc > DateTime.UtcNow))
            {
                u.FailedAttempts++;
                if (u.FailedAttempts >= 5) { u.LockoutUntilUtc = DateTime.UtcNow.AddMinutes(15); u.FailedAttempts = 0; }
                await db.SaveChangesAsync();
            }
            ModelState.AddModelError("", "Не удалось войти. Проверьте логин и пароль. После 5 ошибок вход блокируется на 15 минут.");
            return View(f);
        }
        u.FailedAttempts = 0; u.LockoutUntilUtc = null;
        if (result == PasswordVerificationResult.SuccessRehashNeeded) u.PasswordHash = hasher.HashPassword(u, f.Password);
        db.AuditEntries.Add(new() { ActorId = u.Id, Action = $"Вход пользователя {u.Login}" });
        await db.SaveChangesAsync();
        await SignIn(u);
        return Url.IsLocalUrl(f.ReturnUrl) ? LocalRedirect(f.ReturnUrl!) : RedirectToAction("Index", "Home");
    }

    private Task SignIn(User u) => HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(new ClaimsIdentity(new[] {
            new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()), new Claim(ClaimTypes.Name, u.FullName),
            new Claim(ClaimTypes.Role, u.Role), new Claim("stamp", u.SecurityStamp)
        }, CookieAuthenticationDefaults.AuthenticationScheme)));

    [Authorize, HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [Authorize, HttpGet]
    public IActionResult Password() => View(new PasswordForm());

    [Authorize, HttpPost]
    public async Task<IActionResult> Password(PasswordForm f)
    {
        if (!ModelState.IsValid) return View(f);
        var u = await db.Users.FindAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!));
        if (u == null) return Challenge();
        if (hasher.VerifyHashedPassword(u, u.PasswordHash, f.CurrentPassword) == PasswordVerificationResult.Failed)
        { ModelState.AddModelError("", "Текущий пароль неверен."); return View(f); }
        u.PasswordHash = hasher.HashPassword(u, f.NewPassword); u.SecurityStamp = Guid.NewGuid().ToString();
        db.AuditEntries.Add(new() { ActorId = u.Id, Action = "Изменён пароль" });
        await db.SaveChangesAsync(); await SignIn(u);
        TempData["Success"] = "Пароль изменён. Остальные сеансы завершены.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Denied() { Response.StatusCode = 403; return View(); }
}
