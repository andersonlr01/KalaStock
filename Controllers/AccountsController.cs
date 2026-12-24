using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using System.Data;
using System.Text.RegularExpressions;

namespace KalaStock;
[ApiExplorerSettings(IgnoreApi = true), AutoValidateAntiforgeryToken]
public class AccountsController(Store db, Inventory inventory) : Controller
{
    [AllowAnonymous, HttpGet("/login")]
    public IActionResult Login(bool register = false)
    {
        ViewBag.Register = register;
        ViewBag.First = !db.Users.Any();
        return View();
    }

    [AllowAnonymous, HttpPost("/login"), EnableRateLimiting("login")]
    public async Task<IActionResult> Enter(string name, string password, bool register)
    {
        name = (name ?? "").Trim().ToLowerInvariant();
        var hasher = new PasswordHasher<Account>();
        IActionResult Fail(string message)
        {
            TempData["Error"] = message;
            return Redirect(register ? "/login?register=true" : "/login");
        }

        Account? user;
        if (register)
        {
            if (!Regex.IsMatch(name, @"^[a-z0-9._-]{3,40}$") || password?.Length is null or < 10 or > 128)
                return Fail("Invalid username or password length.");
            using var tx = db.Database.BeginTransaction(IsolationLevel.Serializable);
            user = new Account
            {
                Name = name,
                Role = db.Users.Any() ? "Viewer" : "Admin"
            };
            user.Hash = hasher.HashPassword(user, password);
            db.Users.Add(user);
            try
            {
                inventory.Commit();
                tx.Commit();
            }
            catch (Rule)
            {
                return Fail("Username already taken.");
            }
        }
        else
        {
            user = db.Users.SingleOrDefault(x => x.Name == name);
            if (user == null || string.IsNullOrEmpty(password) || hasher.VerifyHashedPassword(user, user.Hash, password) == PasswordVerificationResult.Failed)
                return Fail("Invalid credentials.");
        }

        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, user.Name), new Claim(ClaimTypes.Role, user.Role) }, "session");
        await HttpContext.SignInAsync("session", new ClaimsPrincipal(identity));
        return Redirect("/");
    }

    [HttpPost("/logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync("session");
        return Redirect("/login");
    }
}
