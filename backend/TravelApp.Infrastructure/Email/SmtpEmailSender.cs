using System.Net.Mail;
using System.Net.Mime;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TravelApp.Application.Common.Interfaces;

namespace TravelApp.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Empty: emails are only logged (the UI still shows the invite link to copy).</summary>
    public string? SmtpHost { get; init; }
    public int SmtpPort { get; init; } = 1025;
    public string From { get; init; } = "no-reply@travelpromo.local";
    public string FromName { get; init; } = "TravelPromo";
}

/// <summary>
/// Plain SMTP sender: Mailpit in development (http://localhost:8025), any relay in production.
/// Authenticated/TLS relays can be added via configuration when deploying.
/// </summary>
internal sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string html, string text, CancellationToken cancellationToken)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.SmtpHost))
        {
            logger.LogInformation("Email to {To} not sent (no SMTP host configured): {Subject}", to, subject);
            throw new InvalidOperationException("No SMTP host is configured.");
        }

        using var message = new MailMessage { From = new MailAddress(o.From, o.FromName), Subject = subject };
        message.To.Add(to);
        message.Body = text;
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, null, MediaTypeNames.Text.Html));

        using var client = new SmtpClient(o.SmtpHost, o.SmtpPort);
        await client.SendMailAsync(message, cancellationToken);
        logger.LogInformation("Emailed {To}: {Subject}", to, subject);
    }
}
