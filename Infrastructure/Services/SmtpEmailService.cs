using System.Net;
using System.Net.Mail;
using System.Text;

using Domain.Services;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Shared.Options;

namespace Infrastructure.Services;

public class SmtpEmailService : IEmailService
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(IOptions<EmailOptions> options, ILogger<SmtpEmailService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public Task SendPasswordResetEmailAsync(string email, string name, string resetUrl, CancellationToken cancellationToken)
    {
        var body = RenderEmail(name, "Reset your password", "Let's get you back in.",
            "We received a request to reset your SprintLabs password. Choose a new password using the button below.",
            "Reset password", resetUrl, "If you didn't request a password reset, you can ignore this email. Your password will stay the same.");
        return SendAsync(email, "Reset your SprintLabs password", body, cancellationToken);
    }

    public Task SendCommunityInvitationEmailAsync(string email, string name, string communityName, string invitationUrl, CancellationToken cancellationToken)
    {
        var body = RenderEmail(name, "You're invited", "Great learning starts together.",
            $"You've been invited to join {communityName} as a teacher on SprintLabs. Set up your account to access your classes and start your teaching journey.",
            "Set up teacher account", invitationUrl, "If you weren't expecting this invitation, you can ignore this email.");
        return SendAsync(email, $"Invitation to {communityName}", body, cancellationToken);
    }

    public Task SendCommunityAdminSetupEmailAsync(string email, string name, string communityName, string setupUrl, CancellationToken cancellationToken)
    {
        var body = RenderEmail(name, "Your school, connected", "Welcome to SprintLabs.",
            $"You've been selected as the community administrator for {communityName}. Set up your account to manage your school, teachers and students.",
            "Set up administrator account", setupUrl, "If you weren't expecting this email, contact the person who manages your school on SprintLabs.");
        return SendAsync(email, $"Set up your {communityName} administrator account", body, cancellationToken);
    }

    private static string RenderEmail(string name, string title, string subtitle, string description, string action, string url, string notice)
    {
        // Encode every dynamic value, including URLs used in attributes and the fallback link.
        var greeting = string.IsNullOrWhiteSpace(name) ? "Hello," : $"Hello {name.Trim()},";
        var link = WebUtility.HtmlEncode(url);
        return $"""
            <!doctype html>
            <html lang="en">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{WebUtility.HtmlEncode(title)} | SprintLabs</title></head>
            <body style="margin:0;padding:0;background-color:#f1f4f9;color:#25334a;-webkit-text-size-adjust:100%;">
              <div style="display:none;font-size:1px;line-height:1px;max-height:0;max-width:0;opacity:0;overflow:hidden;mso-hide:all;">{WebUtility.HtmlEncode(description)}</div>
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#f1f4f9;">
                <tr><td align="center" style="padding:32px 16px;">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:580px;font-family:Arial,Helvetica,sans-serif;">
                    <tr><td style="padding:0 0 20px 4px;color:#162b55;font-size:23px;font-weight:700;letter-spacing:-0.5px;">Sprint<span style="color:#6d4ce8;">Labs</span></td></tr>
                    <tr><td style="background-color:#ffffff;border:1px solid #e0e6ef;border-radius:16px;overflow:hidden;">
                      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                        <tr><td style="height:6px;line-height:6px;font-size:1px;background-color:#6d4ce8;border-radius:16px 16px 0 0;">&nbsp;</td></tr>
                        <tr><td style="padding:32px 28px 12px;">
                          <p style="margin:0 0 12px;color:#6d4ce8;font-size:12px;line-height:18px;font-weight:700;letter-spacing:1.5px;text-transform:uppercase;">{WebUtility.HtmlEncode(subtitle)}</p>
                          <h1 style="margin:0;color:#162b55;font-size:30px;line-height:38px;font-weight:700;">{WebUtility.HtmlEncode(title)}</h1>
                        </td></tr>
                        <tr><td style="padding:12px 28px 0;font-size:16px;line-height:26px;">
                          <p style="margin:0 0 12px;">{WebUtility.HtmlEncode(greeting)}</p>
                          <p style="margin:0;">{WebUtility.HtmlEncode(description)}</p>
                        </td></tr>
                        <tr><td style="padding:28px;">
                          <table role="presentation" cellpadding="0" cellspacing="0" border="0"><tr><td bgcolor="#6d4ce8" style="border-radius:8px;text-align:center;mso-padding-alt:15px 24px;">
                            <a href="{link}" style="display:inline-block;padding:15px 24px;border:1px solid #6d4ce8;border-radius:8px;color:#ffffff;font-size:15px;line-height:22px;font-weight:700;text-decoration:none;">{WebUtility.HtmlEncode(action)}</a>
                          </td></tr></table>
                        </td></tr>
                        <tr><td style="padding:0 28px 28px;">
                          <p style="margin:0;padding:16px;background-color:#f5f6fc;border-radius:8px;color:#596579;font-size:13px;line-height:21px;">{WebUtility.HtmlEncode(notice)}</p>
                        </td></tr>
                        <tr><td style="padding:20px 28px 28px;border-top:1px solid #edf0f5;">
                          <p style="margin:0 0 8px;color:#68758a;font-size:12px;line-height:20px;">Button not working? Copy and paste this link into your browser:</p>
                          <a href="{link}" style="color:#6442d9;font-size:12px;line-height:20px;word-break:break-all;overflow-wrap:anywhere;">{link}</a>
                        </td></tr>
                      </table>
                    </td></tr>
                    <tr><td align="center" style="padding:22px 12px;color:#7c8799;font-size:12px;line-height:20px;">SprintLabs &middot; Learn. Play. Grow.<br>This is an automated email. Please do not reply.</td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;
    }

    private async Task SendAsync(string email, string subject, string htmlBody, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Host) || string.IsNullOrWhiteSpace(_options.SenderEmail))
        {
            throw new InvalidOperationException("SMTP email is not configured.");
        }

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.EnableSsl,
            Timeout = _options.TimeoutMilliseconds,
            UseDefaultCredentials = string.IsNullOrWhiteSpace(_options.Username)
        };
        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            client.Credentials = new NetworkCredential(_options.Username, _options.Password);
        }

        using var message = new MailMessage(new MailAddress(_options.SenderEmail, _options.SenderName), new MailAddress(email))
        {
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
            Body = htmlBody,
            IsBodyHtml = true
        };
        try
        {
            await client.SendMailAsync(message, cancellationToken);
        }
        catch (SmtpException exception)
        {
            _logger.LogWarning(exception, "SMTP delivery failed for recipient domain {RecipientDomain}.", GetDomain(email));
            throw new InvalidOperationException("Unable to send email.", exception);
        }
    }

    private static string GetDomain(string email)
    {
        return email.Split('@').LastOrDefault() ?? "unknown";
    }
}
