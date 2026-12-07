using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;
using TradeLiga.Models;

namespace TradeLiga.Services;

public sealed class RegistrationMail(IConfiguration config, IMemoryCache cache)
{
    public const string Cookie = "TradeLiga.Registration";
    public const string ResetCookie = "TradeLiga.PasswordReset";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly object gate = new();

    private sealed class Challenge(AppUser user, string code)
    {
        public AppUser User { get; } = user;
        public string Code { get; } = code;
        public int Attempts { get; set; }
    }

    public bool Enabled => config.GetValue<bool>("RegistrationMail:Enabled");

    public bool RecoveryConfigured => !string.IsNullOrWhiteSpace(config["RegistrationMail:Host"]) &&
        MailAddress.TryCreate(config["RegistrationMail:From"], out _);

    public Task<(string? Ticket, string? Error)> StartAsync(AppUser user, IPAddress? client, CancellationToken cancellationToken) =>
        SendAsync(user, client, cancellationToken, reset: false);

    public Task<(string? Ticket, string? Error)> StartResetAsync(AppUser user, IPAddress? client, CancellationToken cancellationToken) =>
        SendAsync(user, client, cancellationToken, reset: true);

    private async Task<(string? Ticket, string? Error)> SendAsync(AppUser user, IPAddress? client,
        CancellationToken cancellationToken, bool reset)
    {
        var settings = config.GetSection("RegistrationMail");
        var host = settings["Host"];
        var from = settings["From"];
        if (!int.TryParse(settings["Port"] ?? "587", out var port) || port is < 1 or > 65535 ||
            !bool.TryParse(settings["StartTls"] ?? "true", out var startTls) ||
            string.IsNullOrWhiteSpace(host) || !MailAddress.TryCreate(from, out var sender))
            return (null, "Почтовый сервис ещё не настроен. Обратитесь к администратору.");

        if (!MailAddress.TryCreate(user.Email, out var recipient) || recipient.Address != user.Email)
            return (null, "Проверьте адрес электронной почты.");

        var throttle = "registration-send:" + user.NormalizedEmail;
        var source = "registration-source:" + client;
        lock (gate)
        {
            if (cache.TryGetValue(throttle, out _))
                return (null, "Для этого адреса недавно запрошен код. Повторите через минуту.");
            var sends = cache.Get<Queue<DateTimeOffset>>(source) ?? new();
            var now = DateTimeOffset.UtcNow;
            while (sends.TryPeek(out var oldest) && oldest <= now.AddMinutes(-10)) sends.Dequeue();
            if (sends.Count >= 12)
                return (null, "Слишком много писем за короткое время. Повторите через десять минут.");
            sends.Enqueue(now);
            cache.Set(source, sends, TimeSpan.FromMinutes(10));
            cache.Set(throttle, true, TimeSpan.FromMinutes(1));
        }

        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
        using var message = new MailMessage(sender, recipient)
        {
            Subject = reset ? "Восстановление пароля TradeLiga" : "Код регистрации в TradeLiga",
            Body = $"Ваш код {(reset ? "для смены пароля" : "регистрации")}: {code}. Он действует 10 минут. Если вы не запрашивали код, просто удалите письмо."
        };
        using var smtp = new SmtpClient(host, port)
        {
            EnableSsl = startTls,
            Credentials = string.IsNullOrEmpty(settings["Username"]) ? null :
                new NetworkCredential(settings["Username"], settings["Password"])
        };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await smtp.SendMailAsync(message, deadline.Token);
        }
        catch (SmtpException)
        {
            return (null, "Не удалось отправить письмо. Повторите регистрацию через минуту.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, "Почтовый сервер не ответил вовремя. Повторите через минуту.");
        }

        var ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        cache.Set((reset ? "password-reset:" : "registration:") + ticket, new Challenge(user, code), Lifetime);
        return (ticket, null);
    }

    public async Task<(string? Ticket, string? Error)> ResendAsync(string? ticket, IPAddress? client, CancellationToken cancellationToken)
    {
        var key = "registration:" + ticket;
        const string expired = "Код больше не действует. Начните регистрацию заново.";
        if (!cache.TryGetValue<Challenge>(key, out var previous) || previous is null)
            return (null, expired);

        var result = await StartAsync(previous.User, client, cancellationToken);
        if (result.Ticket is null) return result;
        lock (gate)
        {
            if (!cache.TryGetValue(key, out Challenge? current) || current != previous)
            {
                cache.Remove("registration:" + result.Ticket);
                return (null, expired);
            }
            cache.Remove(key);
            return result;
        }
    }

    public AppUser? Verify(string? ticket, string? code, out string error) =>
        VerifyChallenge("registration:" + ticket, code, out error);

    public AppUser? VerifyReset(string? ticket, string? code) =>
        VerifyChallenge("password-reset:" + ticket, code, out _);

    public bool HasResetFor(string? ticket, string email) =>
        cache.TryGetValue<Challenge>("password-reset:" + ticket, out var challenge) &&
        challenge?.User.NormalizedEmail == email;

    private AppUser? VerifyChallenge(string key, string? code, out string error)
    {
        lock (gate)
        {
            if (!cache.TryGetValue<Challenge>(key, out var challenge) || challenge is null)
            {
                error = "Код больше не действует. Начните регистрацию заново.";
                return null;
            }
            if (challenge.Code != code?.Trim())
            {
                if (++challenge.Attempts >= 5)
                {
                    cache.Remove(key);
                    error = "Лимит попыток исчерпан. Начните регистрацию заново.";
                }
                else error = "Неверный код. Проверьте письмо.";
                return null;
            }
            cache.Remove(key);
            error = "";
            return challenge.User;
        }
    }
}
