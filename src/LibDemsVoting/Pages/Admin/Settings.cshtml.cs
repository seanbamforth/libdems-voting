using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LibDemsVoting.Pages.Admin;

public class SettingsModel(SiteSettings settings) : PageModel
{
    [BindProperty]
    public SiteSettingsModel Input { get; set; } = new();

    /// <summary>Password field is left blank on display; blank on save means "unchanged".</summary>
    public bool HasSmtpPassword { get; set; }

    public async Task OnGetAsync()
    {
        Input = await settings.GetAsync();
        HasSmtpPassword = !string.IsNullOrEmpty(Input.SmtpPassword);
        Input.SmtpPassword = "";
        if (string.IsNullOrEmpty(Input.SiteRootUrl))
            Input.SiteRootUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!Uri.TryCreate(Input.SiteRootUrl?.Trim(), UriKind.Absolute, out var root) || root.Scheme is not ("http" or "https"))
            ModelState.AddModelError("Input.SiteRootUrl", "Enter the full web address, e.g. https://vote.example.org");
        if (!SiteSettings.IsValidZone(Input.TimeZoneId ?? ""))
            ModelState.AddModelError("Input.TimeZoneId", "Unknown time zone. Use an IANA name such as Europe/London.");
        if (!ModelState.IsValid) return Page();

        if (string.IsNullOrEmpty(Input.SmtpPassword))
            Input.SmtpPassword = (await settings.GetAsync()).SmtpPassword;

        await settings.SaveAsync(Input);
        TempData["Message"] = "Settings saved.";
        return RedirectToPage();
    }
}
