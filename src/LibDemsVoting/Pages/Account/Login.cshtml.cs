using System.ComponentModel.DataAnnotations;
using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Pages.Account;

public class LoginModel(AppDbContext db) : PageModel
{
    [BindProperty, Required, EmailAddress]
    public string Email { get; set; } = "";

    [BindProperty, Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await db.Users.AnyAsync()) return RedirectToPage("Setup");
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl)
    {
        if (!ModelState.IsValid) return Page();

        var email = Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email);
        if (user is null || !UserAccounts.CheckPassword(user, Password))
        {
            ModelState.AddModelError("", "Incorrect email address or password.");
            return Page();
        }

        await UserAccounts.SignInAsync(HttpContext, user);
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
    }
}
