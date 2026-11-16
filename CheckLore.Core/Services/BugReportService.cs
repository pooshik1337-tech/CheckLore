using System.Text;
using System.Text.Json;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Serilog;

namespace CheckLore.Core.Services;

/// <summary>
/// Отправляет баг-репорт на почту: описание пользователя + последние 100 строк лога.
/// Учётные данные SMTP читаются из локального secrets.json (не хранится в Git).
/// </summary>
public sealed class BugReportService
{
    private const int LogTailLines = 100;

    private sealed class BugReportSecrets
    {
        public string? SenderEmail { get; set; }
        public string? SenderName { get; set; }
        public string? SenderAppPassword { get; set; }
        public string? RecipientEmail { get; set; }
        public string? SmtpHost { get; set; }
        public int? SmtpPort { get; set; }
    }

    private readonly BugReportSecrets? _secrets;

    public static string DefaultSecretsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "CheckLore", "CheckLoreWorkspace", "secrets.json");

    /// <summary>Последняя ошибка отправки/конфигурации (для лога/диагностики).</summary>
    public string? LastError { get; private set; }

    /// <summary>True, если secrets.json найден и содержит валидные SMTP-данные.</summary>
    public bool IsConfigured => _secrets is not null;

    public BugReportService(string? secretsPath = null)
    {
        var path = secretsPath ?? DefaultSecretsPath;
        _secrets = TryLoadSecrets(path, out var reason);
        if (_secrets is null)
        {
            LastError = reason;
            Serilog.Log.Warning("Bug report disabled: secrets config missing or invalid. Path={Path}. Reason={Reason}", path, reason);
        }
    }

    public static bool IsSecretsConfigured(string? secretsPath = null)
        => TryLoadSecrets(secretsPath ?? DefaultSecretsPath, out _) is not null;

    private static BugReportSecrets? TryLoadSecrets(string path, out string reason)
    {
        try
        {
            if (!File.Exists(path))
            {
                reason = "secrets.json not found";
                return null;
            }

            var json = File.ReadAllText(path, Encoding.UTF8);
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var s = JsonSerializer.Deserialize<BugReportSecrets>(json, opts);
            if (s is null)
            {
                reason = "secrets.json is empty or invalid";
                return null;
            }

            if (string.IsNullOrWhiteSpace(s.SenderEmail) ||
                string.IsNullOrWhiteSpace(s.SenderAppPassword) ||
                string.IsNullOrWhiteSpace(s.RecipientEmail))
            {
                reason = "secrets.json is missing required fields (senderEmail, senderAppPassword, recipientEmail)";
                return null;
            }

            s.SenderEmail = s.SenderEmail.Trim();
            s.SenderAppPassword = s.SenderAppPassword.Trim();
            s.RecipientEmail = s.RecipientEmail.Trim();
            s.SenderName = string.IsNullOrWhiteSpace(s.SenderName) ? "CheckLore Bug Bot" : s.SenderName.Trim();
            s.SmtpHost = string.IsNullOrWhiteSpace(s.SmtpHost) ? "smtp.gmail.com" : s.SmtpHost.Trim();
            if (s.SmtpPort is null or <= 0) s.SmtpPort = 587;

            reason = string.Empty;
            return s;
        }
        catch (Exception ex)
        {
            reason = ex.Message;
            return null;
        }
    }

    /// <summary>
    /// Формирует и отправляет письмо. Возвращает true при успехе;
    /// любые ошибки (нет интернета, неверный пароль, SMTP недоступен) — false.
    /// userEmail (необязательно) попадает в Reply-To, чтобы ответить пользователю.
    /// </summary>
    public async Task<bool> SendReportAsync(string userDescription, string? userEmail = null)
    {
        LastError = null;
        if (_secrets is null)
        {
            LastError ??= "Bug report is not configured.";
            Serilog.Log.Warning("Bug report send skipped: {Reason}", LastError);
            return false;
        }

        try
        {
            var logLines = ReadLastLogLines(LogTailLines);
            var replyEmail = userEmail?.Trim();

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_secrets.SenderName, _secrets.SenderEmail!));
            message.To.Add(MailboxAddress.Parse(_secrets.RecipientEmail!));
            message.Subject = "Баг-репорт из CheckLore";

            if (!string.IsNullOrWhiteSpace(replyEmail))
            {
                try { message.ReplyTo.Add(MailboxAddress.Parse(replyEmail)); }
                catch { /* некорректный email не должен ломать отправку */ }
            }

            var body = new StringBuilder();
            body.AppendLine("Описание от пользователя:");
            body.AppendLine(string.IsNullOrWhiteSpace(userDescription)
                ? "(пользователь не добавил описание)"
                : userDescription.Trim());
            body.AppendLine();
            body.AppendLine("Email для ответа: " +
                (string.IsNullOrWhiteSpace(replyEmail) ? "(не указан)" : replyEmail));
            body.AppendLine();
            body.AppendLine("--- ПОСЛЕДНИЕ 100 СТРОК ЛОГА ---");
            body.AppendLine(logLines.Length == 0
                ? "(лог недоступен или пуст)"
                : string.Join(Environment.NewLine, logLines));

            message.Body = new TextPart("plain") { Text = body.ToString() };

            var primaryPort = _secrets.SmtpPort!.Value;
            try
            {
                await SendViaAsync(message, primaryPort, SecureSocketOptions.StartTls);
                return true;
            }
            catch (Exception primaryEx)
            {
                // Некоторые сети/антивирусы блокируют 587/STARTTLS — пробуем 465/SSL.
                try
                {
                    await SendViaAsync(message, 465, SecureSocketOptions.SslOnConnect);
                    return true;
                }
                catch (Exception fallbackEx)
                {
                    LastError =
                        $"SMTP {primaryPort}/STARTTLS: {primaryEx}{Environment.NewLine}{Environment.NewLine}" +
                        $"SMTP 465/SSL: {fallbackEx}";
                    return false;
                }
            }
        }
        catch (Exception ex)
        {
            LastError = ex.ToString();
            return false;
        }
    }

    private async Task SendViaAsync(
        MimeMessage message, int port, SecureSocketOptions socketOptions)
    {
        if (_secrets is null) throw new InvalidOperationException("Bug report is not configured.");
        using var client = new SmtpClient { Timeout = 30_000 };
        await client.ConnectAsync(_secrets.SmtpHost!, port, socketOptions);
        await client.AuthenticateAsync(_secrets.SenderEmail!, _secrets.SenderAppPassword!);
        await client.SendAsync(message);
        await client.DisconnectAsync(true);
    }

    private static string[] ReadLastLogLines(int count)
    {
        try
        {
            var logsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "CheckLore", "CheckLoreWorkspace", "logs");

            if (!Directory.Exists(logsDir))
                return Array.Empty<string>();

            var logFile = Directory.GetFiles(logsDir, "app*.log")
                .Select(p => new FileInfo(p))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault();

            if (logFile == null || !logFile.Exists)
                return Array.Empty<string>();

            try
            {
                return File.ReadLines(logFile.FullName, Encoding.UTF8)
                    .TakeLast(count)
                    .ToArray();
            }
            catch (IOException)
            {
                using var fs = new FileStream(
                    logFile.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var sr = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                var lines = new List<string>();
                while (sr.ReadLine() is { } line)
                    lines.Add(line);
                return lines.TakeLast(count).ToArray();
            }
        }
        catch
        {
            return Array.Empty<string>();
        }
    }
}
