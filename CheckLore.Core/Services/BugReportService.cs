using System.Text;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace CheckLore.Core.Services;

/// <summary>
/// Отправляет баг-репорт на почту: описание пользователя + последние 100 строк лога.
/// Учётные данные пока захардкожены (заменить после генерации app-пароля Gmail).
/// </summary>
public sealed class BugReportService
{
    // === ЗАПОЛНИТЕ САМИ ===
    // 1) Включите двухфакторную аутентификацию в Google-аккаунте.
    // 2) Создайте «пароль приложения» (16 символов): https://myaccount.google.com/apppasswords
    // 3) Вставьте email и пароль приложения ниже.
    // Для релиза лучше использовать отдельный бот-ящик (например, checklore.bot@gmail.com),
    // а не личный ящик разработчика: пароль приложения хранится в exe и извлекается.
    private const string SenderEmail = "pooshik.1337@gmail.com";
    private const string SenderName = "CheckLore Bug Bot";
    private const string SenderAppPassword = "emzvpwddvpdkjvhl";
    private const string RecipientEmail = "pooshik.1337@gmail.com"; // ваш личный ящик

    private const string SmtpHost = "smtp.gmail.com";
    private const int SmtpPort = 587;
    private const int LogTailLines = 100;

    /// <summary>Последняя ошибка отправки (для лога/диагностики).</summary>
    public string? LastError { get; private set; }

    /// <summary>
    /// Формирует и отправляет письмо. Возвращает true при успехе;
    /// любые ошибки (нет интернета, неверный пароль, SMTP недоступен) — false.
    /// userEmail (необязательно) попадает в Reply-To, чтобы ответить пользователю.
    /// </summary>
    public async Task<bool> SendReportAsync(string userDescription, string? userEmail = null)
    {
        LastError = null;
        try
        {
            var logLines = ReadLastLogLines(LogTailLines);
            var replyEmail = userEmail?.Trim();

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(SenderName, SenderEmail));
            message.To.Add(MailboxAddress.Parse(RecipientEmail));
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

            try
            {
                await SendViaAsync(message, SmtpPort, SecureSocketOptions.StartTls);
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
                        $"SMTP 587/STARTTLS: {primaryEx}{Environment.NewLine}{Environment.NewLine}" +
                        $"SMTP 465/SSL: {fallbackEx}";
                    return false;
                }
            }
        }
        catch (Exception ex)
        {
            // ошибка формирования письма/чтения лога и т.п.
            LastError = ex.ToString();
            return false;
        }
    }

    private static async Task SendViaAsync(
        MimeMessage message, int port, SecureSocketOptions socketOptions)
    {
        using var client = new SmtpClient { Timeout = 30_000 };
        await client.ConnectAsync(SmtpHost, port, socketOptions);
        await client.AuthenticateAsync(SenderEmail, SenderAppPassword);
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

            // Serilog rolling file: app.log (текущий) и/или appYYYYMMDD.log.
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
                // Файл занят Serilog-ом: читаем с разрешением совместного доступа.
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
