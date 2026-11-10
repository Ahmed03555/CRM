using System.Net;
using System.Net.Mail;
using Crm.Application.Abstractions.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Crm.Infrastructure.Messaging;

public sealed class SmtpOptions
{
    public const string Section = "Smtp";

    public string? Host { get; init; }
    public int Port { get; init; } = 587;
    public bool EnableSsl { get; init; } = true;
    public string? UserName { get; init; }
    public string? Password { get; init; }
    public string From { get; init; } = "crm@localhost";
    public int TimeoutSeconds { get; init; } = 10;
}

/// <summary>SMTP sender with a hard timeout (only ever called from the background worker).</summary>
internal sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken)
    {
        var o = options.Value;
        using var client = new SmtpClient(o.Host, o.Port)
        {
            EnableSsl = o.EnableSsl,
            Timeout = (int)TimeSpan.FromSeconds(o.TimeoutSeconds).TotalMilliseconds,
            Credentials = o.UserName is null ? null : new NetworkCredential(o.UserName, o.Password)
        };

        using var message = new MailMessage(o.From, to, subject, htmlBody) { IsBodyHtml = true };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));
        await client.SendMailAsync(message, timeout.Token);
    }
}

/// <summary>Development fallback when no SMTP host is configured: logs instead of sending.</summary>
internal sealed partial class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken)
    {
        Log(logger, to, subject);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "[dev e-mail] to={To} subject={Subject}")]
    private static partial void Log(ILogger logger, string to, string subject);
}
