using System.Threading.Channels;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace EventTickets.Core.Services;

public class SmtpSettings
{
    public bool Enabled { get; set; } = false;   // false => les e-mails sont seulement écrits dans les logs
    public string Host { get; set; } = "smtp.example.com";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "billetterie@example.com";
    public bool UseSsl { get; set; } = true;
}

public record EmailMessage(string To, string Subject, string HtmlBody, List<(string Name, byte[] Data)>? Attachments = null);

/// <summary>File d'attente : l'application répond immédiatement, l'envoi se fait en arrière-plan.</summary>
public class EmailQueue
{
    private readonly Channel<EmailMessage> _channel = Channel.CreateUnbounded<EmailMessage>();
    public ValueTask EnqueueAsync(EmailMessage m) => _channel.Writer.WriteAsync(m);
    public ChannelReader<EmailMessage> Reader => _channel.Reader;
}

public class EmailWorker(EmailQueue queue, SmtpSettings cfg, ILogger<EmailWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (var m in queue.Reader.ReadAllAsync(ct))
        {
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try { await SendAsync(m, ct); break; }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "Envoi e-mail à {To} échoué (tentative {N}/3)", m.To, attempt);
                    if (attempt < 3) await Task.Delay(TimeSpan.FromSeconds(2 * attempt), ct);
                }
            }
        }
    }

    private async Task SendAsync(EmailMessage m, CancellationToken ct)
    {
        if (!cfg.Enabled)
        {
            log.LogInformation("[E-MAIL SIMULÉ] À={To} Sujet={Subject} PiècesJointes={N}", m.To, m.Subject, m.Attachments?.Count ?? 0);
            return;
        }
        var msg = new MimeMessage();
        msg.From.Add(MailboxAddress.Parse(cfg.From));
        msg.To.Add(MailboxAddress.Parse(m.To));
        msg.Subject = m.Subject;
        var body = new BodyBuilder { HtmlBody = m.HtmlBody };
        foreach (var (name, data) in m.Attachments ?? new())
            body.Attachments.Add(name, data, ContentType.Parse("application/pdf"));
        msg.Body = body.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(cfg.Host, cfg.Port, cfg.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto, ct);
        if (!string.IsNullOrEmpty(cfg.User)) await client.AuthenticateAsync(cfg.User, cfg.Password, ct);
        await client.SendAsync(msg, ct);
        await client.DisconnectAsync(true, ct);
        log.LogInformation("E-mail envoyé à {To} : {Subject}", m.To, m.Subject);
    }
}
