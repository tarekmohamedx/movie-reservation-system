using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MovieReservationSystem.Infrastructure;

/// <summary>SMTP settings; no host configured means delivery is skipped (outbox rows stay Pending).</summary>
public sealed class SmtpOptions
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 25;
    public bool EnableSsl { get; set; }
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string From { get; set; } = "noreply@moviereservations.local";
}

/// <summary>
/// Phase-1 SMTP delivery. The mechanism was unspecified in the requirements; SMTP plus
/// the outbox is the implementation chosen for C36 (see decision D19).
/// </summary>
public sealed class EmailSender
{
    private readonly SmtpOptions _options;
    private readonly ILogger<EmailSender> _logger;

    public EmailSender(IOptions<SmtpOptions> options, ILogger<EmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public bool Configured => !string.IsNullOrWhiteSpace(_options.Host);

    public async Task SendAsync(string recipient, string subject, string body, CancellationToken ct)
    {
        if (!Configured)
        {
            _logger.LogDebug("SMTP is not configured; leaving outbox message for {Recipient} pending.", recipient);
            return;
        }

#pragma warning disable SYSLIB0053 // SmtpClient is legacy, but sufficient for phase-1 offline delivery.
        using var message = new MailMessage(_options.From, recipient.Trim(), subject, body);
        using var client = new SmtpClient(_options.Host, _options.Port) { EnableSsl = _options.EnableSsl };
#pragma warning restore SYSLIB0053

        if (!string.IsNullOrWhiteSpace(_options.User))
            client.Credentials = new NetworkCredential(_options.User, _options.Password);

        await client.SendMailAsync(message, ct);
    }
}
