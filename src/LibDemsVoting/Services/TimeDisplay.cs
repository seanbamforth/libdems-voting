using System.Security.Claims;

namespace LibDemsVoting.Services;

/// <summary>Converts between UTC (as stored) and the site's configured local time zone.</summary>
public class TimeDisplay(SiteSettings settings)
{
    private TimeZoneInfo? _tz;

    public TimeZoneInfo Zone => _tz ??= settings.GetTimeZone();

    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

    public DateTime ToUtc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);

    public string Format(DateTime? utc) => utc is null ? "" : ToLocal(utc.Value).ToString("ddd d MMM yyyy HH:mm");
}

public static class ClaimsExtensions
{
    public static int UserId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
}
