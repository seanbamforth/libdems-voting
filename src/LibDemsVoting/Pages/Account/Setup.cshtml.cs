using System.ComponentModel.DataAnnotations;
using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Pages.Account;

/// <summary>First-run page: creates the initial admin account. Unavailable once any user exists.</summary>
public class SetupModel(AppDbContext db) : PageModel
{
    [BindProperty, Required, Display(Name = "Your name")]
    public string DisplayName { get; set; } = "";

    [BindProperty, Required, EmailAddress]
    public string Email { get; set; } = "";

    [BindProperty, Required, DataType(DataType.Password), MinLength(UserAccounts.MinPasswordLength)]
    public string Password { get; set; } = "";

    [BindProperty, DataType(DataType.Password), Compare(nameof(Password)), Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = "";

    public async Task<IActionResult> OnGetAsync() =>
        await db.Users.AnyAsync() ? RedirectToPage("Login") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (await db.Users.AnyAsync()) return RedirectToPage("Login");
        if (!ModelState.IsValid) return Page();

        var user = new AppUser { DisplayName = DisplayName.Trim(), Email = Email.Trim().ToLowerInvariant(), IsAdmin = true };
        UserAccounts.SetPassword(user, Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        await UserAccounts.SignInAsync(HttpContext, user);
        TempData["Message"] = "Admin account created. Next, fill in the Settings page.";
        return RedirectToPage("/Admin/Settings");
    }
}
