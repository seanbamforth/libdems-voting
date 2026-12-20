using System.ComponentModel.DataAnnotations;
using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Pages.Admin;

public class UsersModel(AppDbContext db) : PageModel
{
    public List<AppUser> Users { get; set; } = [];
    public HashSet<int> ReturningOfficerIds { get; set; } = [];

    public class NewUserInput
    {
        [Required, Display(Name = "Name")]
        public string DisplayName { get; set; } = "";

        [Required, EmailAddress]
        public string Email { get; set; } = "";

        [Required, DataType(DataType.Password), MinLength(UserAccounts.MinPasswordLength)]
        public string Password { get; set; } = "";

        [Display(Name = "Administrator")]
        public bool IsAdmin { get; set; }
    }

    [BindProperty]
    public NewUserInput Input { get; set; } = new();

    public async Task OnGetAsync() => await LoadAsync();

    private async Task LoadAsync()
    {
        Users = await db.Users.OrderBy(u => u.DisplayName).ToListAsync();
        ReturningOfficerIds = (await db.Selections.Select(s => s.ReturningOfficerId).Distinct().ToListAsync()).ToHashSet();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        var email = Input.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
            ModelState.AddModelError("Input.Email", "A user with that email address already exists.");
        if (!ModelState.IsValid)
        {
            await LoadAsync();
            return Page();
        }

        var user = new AppUser { DisplayName = Input.DisplayName.Trim(), Email = email, IsAdmin = Input.IsAdmin };
        UserAccounts.SetPassword(user, Input.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        TempData["Message"] = $"User {user.DisplayName} added. Give them their password securely; they can change it after logging in.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleAdminAsync(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (user.Id == User.UserId())
        {
            TempData["Error"] = "You cannot change your own administrator status.";
            return RedirectToPage();
        }
        user.IsAdmin = !user.IsAdmin;
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostResetPasswordAsync(int id, string newPassword)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < UserAccounts.MinPasswordLength)
        {
            TempData["Error"] = $"Passwords must be at least {UserAccounts.MinPasswordLength} characters.";
            return RedirectToPage();
        }
        UserAccounts.SetPassword(user, newPassword);
        await db.SaveChangesAsync();
        TempData["Message"] = $"Password reset for {user.DisplayName}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (user.Id == User.UserId())
            TempData["Error"] = "You cannot delete your own account.";
        else if (await db.Selections.AnyAsync(s => s.ReturningOfficerId == id))
            TempData["Error"] = $"{user.DisplayName} is returning officer for a selection and cannot be deleted.";
        else
        {
            db.Users.Remove(user);
            await db.SaveChangesAsync();
            TempData["Message"] = $"User {user.DisplayName} deleted.";
        }
        return RedirectToPage();
    }
}
