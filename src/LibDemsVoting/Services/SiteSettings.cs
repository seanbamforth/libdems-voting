using LibDemsVoting.Data;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Services;

public class SiteSettingsModel
{
    public string SiteRootUrl { get; set; } = "";
    public string TimeZoneId { get; set; } = "Europe/London";
    public string SmtpHost { get; set; } = "";
    public int SmtpPort { get; set; } = 587;
    public bool SmtpUseStartTls { get; set; } = true;
    public string SmtpUsername { get; set; } = "";
    public string SmtpPassword { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "";
}

/// <summary>Reads and writes site-wide settings held as key/value rows.</summary>
public class SiteSettings(AppDbContext db)
{
    public async Task<SiteSettingsModel> GetAsync()
    {
        var rows = await db.Settings.ToDictionaryAsync(s => s.Key, s => s.Value ?? "");
        var m = new SiteSettingsModel();
        string Get(string key, string fallback) => rows.TryGetValue(key, out var v) ? v : fallback;

        m.SiteRootUrl = Get(nameof(m.SiteRootUrl), m.SiteRootUrl);
        m.TimeZoneId = Get(nameof(m.TimeZoneId), m.TimeZoneId);
        m.SmtpHost = Get(nameof(m.SmtpHost), m.SmtpHost);
        m.SmtpPort = int.TryParse(Get(nameof(m.SmtpPort), ""), out var port) ? port : m.SmtpPort;
        m.SmtpUseStartTls = bool.TryParse(Get(nameof(m.SmtpUseStartTls), ""), out var tls) ? tls : m.SmtpUseStartTls;
        m.SmtpUsername = Get(nameof(m.SmtpUsername), m.SmtpUsername);
        m.SmtpPassword = Get(nameof(m.SmtpPassword), m.SmtpPassword);
        m.FromAddress = Get(nameof(m.FromAddress), m.FromAddress);
        m.FromName = Get(nameof(m.FromName), m.FromName);
        return m;
    }

    public async Task SaveAsync(SiteSettingsModel m)
    {
        // Model binding turns blank fields into null, so normalise everything here.
        static string Clean(string? s) => s?.Trim() ?? "";
        var values = new Dictionary<string, string>
        {
            [nameof(m.SiteRootUrl)] = Clean(m.SiteRootUrl).TrimEnd('/'),
            [nameof(m.TimeZoneId)] = Clean(m.TimeZoneId),
            [nameof(m.SmtpHost)] = Clean(m.SmtpHost),
            [nameof(m.SmtpPort)] = m.SmtpPort.ToString(),
            [nameof(m.SmtpUseStartTls)] = m.SmtpUseStartTls.ToString(),
            [nameof(m.SmtpUsername)] = Clean(m.SmtpUsername),
            [nameof(m.SmtpPassword)] = m.SmtpPassword ?? "",
            [nameof(m.FromAddress)] = Clean(m.FromAddress),
            [nameof(m.FromName)] = Clean(m.FromName),
        };
        var existing = await db.Settings.ToDictionaryAsync(s => s.Key);
        foreach (var (key, value) in values)
        {
            if (existing.TryGetValue(key, out var row)) row.Value = value;
            else db.Settings.Add(new AppSetting { Key = key, Value = value });
        }
        await db.SaveChangesAsync();
    }

    public async Task<TimeZoneInfo> GetTimeZoneAsync() => ResolveZone((await GetAsync()).TimeZoneId);

    public TimeZoneInfo GetTimeZone() =>
        ResolveZone(db.Settings.Find(nameof(SiteSettingsModel.TimeZoneId))?.Value ?? new SiteSettingsModel().TimeZoneId);

    public static bool IsValidZone(string id) => TimeZoneInfo.TryFindSystemTimeZoneById(id, out _);

    private static TimeZoneInfo ResolveZone(string id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz) ? tz : TimeZoneInfo.Utc;
}
