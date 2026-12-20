using System.Net;
using System.Security.Cryptography;
using LibDemsVoting.Data;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace LibDemsVoting.Services;

public static class Tokens
{
    public static string New() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>
/// Builds and sends voting invitations. If no SMTP host is configured the messages are written
/// as .eml files to App_Data/outbox instead, which is handy for testing.
/// </summary>
public class VoterEmailSender(SiteSettings settings, IWebHostEnvironment env, ILogger<VoterEmailSender> log)
{
    public const string DefaultSubject = "Your ballot: {Selection}";

    public const string DefaultBody =
        """
        Dear {Name},

        You are entitled to vote in {Selection}.

        Please use the link below to cast your vote. The link is personal to you - please do not share it.

        {Link}

        Voting closes at {ClosesAt}.

        Your vote is anonymous: the returning officer, {ReturningOfficer}, can see how many people have voted and the ballots cast, but not who cast which ballot.
        """;

    public record SendSummary(int Sent, int Failed, string? Problem);

    public async Task<SendSummary> SendAsync(Selection selection, IEnumerable<Voter> voters, CancellationToken ct = default)
    {
        var s = await settings.GetAsync();
        if (string.IsNullOrWhiteSpace(s.SiteRootUrl))
            return new(0, 0, "The website root URL has not been set. Set it on the Settings page first.");
        if (string.IsNullOrWhiteSpace(s.FromAddress))
            return new(0, 0, "The 'from' email address has not been set. Set it on the Settings page first.");

        var tz = await settings.GetTimeZoneAsync();
        int sent = 0, failed = 0;

        using var smtp = new SmtpClient();
        try
        {
            if (!string.IsNullOrWhiteSpace(s.SmtpHost))
            {
                await smtp.ConnectAsync(s.SmtpHost, s.SmtpPort,
                    s.SmtpUseStartTls ? SecureSocketOptions.StartTlsWhenAvailable : SecureSocketOptions.Auto, ct);
                if (!string.IsNullOrEmpty(s.SmtpUsername))
                    await smtp.AuthenticateAsync(s.SmtpUsername, s.SmtpPassword, ct);
            }
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Could not connect to SMTP server");
            return new(0, 0, $"Could not connect to the mail server: {ex.Message}");
        }

        foreach (var voter in voters)
        {
            try
            {
                var message = Build(selection, voter, s, tz);
                if (smtp.IsConnected) await smtp.SendAsync(message, ct);
                else await WriteToOutboxAsync(message, voter, ct);
                voter.EmailSentAtUtc = DateTime.UtcNow;
                voter.EmailError = null;
                sent++;
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Failed to send ballot email to voter {VoterId}", voter.Id);
                voter.EmailError = ex.Message;
                failed++;
            }
        }

        if (smtp.IsConnected) await smtp.DisconnectAsync(true, ct);
        return new(sent, failed, null);
    }

    private MimeMessage Build(Selection selection, Voter voter, SiteSettingsModel s, TimeZoneInfo tz)
    {
        var link = $"{s.SiteRootUrl}/vote/{voter.Token}";
        var pixel = $"{s.SiteRootUrl}/t/{voter.Token}.gif";
        var closes = TimeZoneInfo.ConvertTimeFromUtc(selection.ClosesAtUtc, tz).ToString("dddd d MMMM yyyy 'at' HH:mm");

        string Fill(string template, Func<string, string> enc) => template
            .Replace("{Name}", enc(voter.Name))
            .Replace("{Selection}", enc(selection.Name))
            .Replace("{ClosesAt}", enc(closes))
            .Replace("{ReturningOfficer}", enc(selection.ReturningOfficer?.DisplayName ?? "the returning officer"))
            .Replace("{Link}", link);

        var subject = string.IsNullOrWhiteSpace(selection.EmailSubject) ? DefaultSubject : selection.EmailSubject;
        var body = string.IsNullOrWhiteSpace(selection.EmailBody) ? DefaultBody : selection.EmailBody;

        var text = Fill(body, x => x);
        var html = Fill(WebUtility.HtmlEncode(body), WebUtility.HtmlEncode)
            .Replace(link, $"<a href=\"{link}\">{link}</a>")
            .ReplaceLineEndings("<br>\n");
        html = $"<html><body style=\"font-family:Arial,sans-serif;font-size:15px\">{html}" +
               $"<img src=\"{pixel}\" width=\"1\" height=\"1\" alt=\"\" style=\"display:block\"></body></html>";

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(s.FromName, s.FromAddress));
        message.To.Add(new MailboxAddress(voter.Name, voter.Email));
        message.Subject = Fill(subject, x => x);
        message.Body = new BodyBuilder { TextBody = text, HtmlBody = html }.ToMessageBody();
        return message;
    }

    private async Task WriteToOutboxAsync(MimeMessage message, Voter voter, CancellationToken ct)
    {
        var dir = Path.Combine(env.ContentRootPath, "App_Data", "outbox");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-voter{voter.Id}.eml");
        await message.WriteToAsync(file, ct);
    }
}
