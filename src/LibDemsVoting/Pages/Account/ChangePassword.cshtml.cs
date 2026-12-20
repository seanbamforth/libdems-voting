using System.ComponentModel.DataAnnotations;
using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LibDemsVoting.Pages.Account;

public class ChangePasswordModel(AppDbContext db) : PageModel
{
    [BindProperty, Required, DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = "";

    [BindProperty, Required, DataType(DataType.Password), MinLength(UserAccounts.MinPasswordLength), Display(Name = "New password")]
    public string NewPassword { get; set; } = "";

    [BindProperty, DataType(DataType.Password), Compare(nameof(NewPassword)), Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = "";

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var user = await db.Users.FindAsync(User.UserId());
        if (user is null) return NotFound();
        if (!UserAccounts.CheckPassword(user, CurrentPassword))
        {
            ModelState.AddModelError(nameof(CurrentPassword), "Current password is incorrect.");
            return Page();
        }

        UserAccounts.SetPassword(user, NewPassword);
        await db.SaveChangesAsync();
        TempData["Message"] = "Password changed.";
        return RedirectToPage("/Index");
    }
}
