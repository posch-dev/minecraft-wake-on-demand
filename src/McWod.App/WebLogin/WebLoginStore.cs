using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;

namespace McWod.App.WebLogin;

/// <summary>
/// Stores the web password and sessions in an owner-only file next to the config. The file is read on every call, so mcwod web-password from the shell takes effect right away.
/// </summary>
/// <param name="path">The path of web-login.json.</param>
/// <param name="time">The clock, which tests can replace.</param>
public sealed class WebLoginStore(string path, TimeProvider time)
{
    /// <summary>
    /// Gets the shortest password length accepted.
    /// </summary>
    public const int MinPasswordLength = 8;

    private const int MaxPasswordLength = 256;
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan RenewAfter = TimeSpan.FromHours(24);
    private readonly Lock _lock = new();

    /// <summary>
    /// Occurs on web_login, web_login_failed and setting_changed (password), for the log.
    /// </summary>
    public event EventHandler<WebhookEvent>? Notable;

    /// <summary>
    /// Gets a value indicating whether a password is set.
    /// </summary>
    public bool HasPassword => Read().Password is not null;

    /// <summary>
    /// Returns whether the LAN needs a login but no password exists yet, so nobody gets in.
    /// </summary>
    /// <param name="web">The web configuration.</param>
    /// <param name="hasPassword">True when a password is saved.</param>
    /// <returns>
    /// True when access is locked out; otherwise, false.
    /// </returns>
    public static bool LockedOut(WebConfig web, bool hasPassword) => !web.LocalOnly() && web.RequirePassword && !hasPassword;

    /// <summary>
    /// Returns the path of web-login.json in the config's folder.
    /// </summary>
    /// <param name="configPath">The path of config.yml.</param>
    /// <returns>
    /// The path of web-login.json next to config.yml.
    /// </returns>
    public static string PathNextTo(string configPath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configPath))!, "web-login.json");

    /// <summary>
    /// Returns why a new password is not accepted, or null when it is fine.
    /// </summary>
    /// <param name="password">The new password.</param>
    /// <returns>
    /// The problem with the password, or null when it is fine.
    /// </returns>
    public static string? PasswordProblem(string password) => password.Length switch
    {
        < MinPasswordLength => $"The password needs at least {MinPasswordLength} characters.",
        > MaxPasswordLength => $"The password can have at most {MaxPasswordLength} characters.",
        _ => null,
    };

    /// <summary>
    /// Returns whether the entered password is right. It is slow on purpose (PBKDF2).
    /// </summary>
    /// <param name="password">The entered password.</param>
    /// <returns>
    /// True when the password is right; otherwise, false, also when no password is set.
    /// </returns>
    public bool CheckPassword(string password)
    {
        var ok = password.Length <= MaxPasswordLength && Read().Password is { } p && p.Matches(password);
        if (!ok)
        {
            Note("web_login_failed");
        }

        return ok;
    }

    /// <summary>
    /// Sets the password and ends every session except the one of keepToken.
    /// </summary>
    /// <param name="password">The new password, which has to pass PasswordProblem first.</param>
    /// <param name="keepToken">The token of the session that changes it and stays logged in, or null when all sessions are ended.</param>
    public void SetPassword(string password, string? keepToken = null)
    {
        var hash = PasswordHash.Create(password);
        var keep = keepToken is null ? null : HashToken(keepToken);
        Change(d =>
        {
            d.Password = hash;
            d.Sessions.RemoveAll(s => s.TokenHash != keep);
        });
        Notable?.Invoke(this, new WebhookEvent { Name = "setting_changed", Time = time.GetUtcNow(), Reason = "web password changed", Who = "web" });
    }

    /// <summary>
    /// Starts a new session after a good password.
    /// </summary>
    /// <returns>
    /// The token for the cookie together with the new session.
    /// </returns>
    public NewSession StartSession()
    {
        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        var session = new WebSession { TokenHash = HashToken(token), Csrf = Base64Url(RandomNumberGenerator.GetBytes(24)), Expires = time.GetUtcNow() + Lifetime };
        Change(d => d.Sessions.Add(session));
        Note("web_login");
        return new NewSession(token, session);
    }

    /// <summary>
    /// Returns the session of a cookie token, or null when there is none.
    /// </summary>
    /// <param name="token">The value of the cookie.</param>
    /// <returns>
    /// The session, or null when the token is unknown or expired.
    /// </returns>
    public WebSession? Find(string? token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        var hash = HashToken(token);
        var now = time.GetUtcNow();
        return Read().Sessions.Find(s => s.TokenHash == hash && s.Expires > now);
    }

    /// <summary>
    /// Renews a sliding session by pushing its expiry to now plus 30 days, with at most one write per day.
    /// </summary>
    /// <param name="token">The value of the cookie.</param>
    /// <returns>
    /// The new expiry, or null when nothing changed because the session is still fresh, unknown or expired.
    /// </returns>
    public DateTimeOffset? Renew(string token)
    {
        var hash = HashToken(token);
        var now = time.GetUtcNow();
        lock (_lock)
        {
            // Change re-reads the file, so look and write in one pass
            DateTimeOffset? renewed = null;
            if (Read().Sessions.Exists(s => s.TokenHash == hash && s.Expires > now && s.Expires < now + Lifetime - RenewAfter))
            {
                Change(d =>
                {
                    // a new password from the shell may have ended it just now
                    if (d.Sessions.Find(s => s.TokenHash == hash) is { } session)
                    {
                        renewed = session.Expires = now + Lifetime;
                    }
                });
            }

            return renewed;
        }
    }

    /// <summary>
    /// Ends a login session so its cookie stops working.
    /// </summary>
    /// <param name="token">The value of the cookie.</param>
    public void EndSession(string token)
    {
        var hash = HashToken(token);
        Change(d => d.Sessions.RemoveAll(s => s.TokenHash == hash));
    }

    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private void Note(string name) => Notable?.Invoke(this, new WebhookEvent { Name = name, Time = time.GetUtcNow() });

    // missing or broken file = no password, web-password writes a new one
    private WebLoginData Read()
    {
        lock (_lock)
        {
            try
            {
                using var f = File.OpenRead(path);
                return JsonSerializer.Deserialize(f, WebLoginJsonContext.Default.WebLoginData) ?? new WebLoginData();
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or JsonException)
            {
                return new WebLoginData();
            }
        }
    }

    private void Change(Action<WebLoginData> change)
    {
        lock (_lock)
        {
            // mcwod web-password writes from another process
            using var only = FileLock.Take(path);
            var d = Read();
            change(d);
            var now = time.GetUtcNow();
            d.Sessions.RemoveAll(s => s.Expires <= now);
            OwnerOnlyFile.Replace(path, JsonSerializer.SerializeToUtf8Bytes(d, WebLoginJsonContext.Default.WebLoginData));
        }
    }
}
