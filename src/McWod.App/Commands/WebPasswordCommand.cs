using System.Text;
using McWod.App.WebLogin;
using McWod.Core.Config;

namespace McWod.App.Commands;

/// <summary>
/// Implements the <c>mcwod web-password</c> command.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static class WebPasswordCommand
{
    /// <summary>
    /// Asks twice for a password without echo, writes web-login.json next to the config and ends all web logins.
    /// </summary>
    /// <returns>
    /// A task with the exit code, where 1 means nothing changed.
    /// </returns>
    public static async Task<int> RunAsync()
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            await Console.Error.WriteLineAsync("mcwod web-password needs a terminal").ConfigureAwait(false);
            return 1;
        }

        string config;
        try
        {
            config = ConfigLoader.FindPath(installed: ConfigPaths.InstalledConfig);
        }
        catch (ConfigException e)
        {
            await Console.Error.WriteLineAsync($"Config error: {e.Message}").ConfigureAwait(false);
            return 1;
        }

        var password = ReadHidden("New web password: ");
        var problem = WebLoginStore.PasswordProblem(password)
            ?? (ReadHidden("Repeat it: ") == password ? null : "The two passwords differ.");
        if (problem is not null)
        {
            await Console.Error.WriteLineAsync(problem + " Nothing changed.").ConfigureAwait(false);
            return 1;
        }

        var file = WebLoginStore.PathNextTo(config);
        try
        {
            new WebLoginStore(file, TimeProvider.System).SetPassword(password);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            await Console.Error.WriteLineAsync($"Cannot write {file}: {e.Message}").ConfigureAwait(false);
            return 1;
        }

        ConfigPaths.GiveOwnerOf(config, file);

        Console.WriteLine($"Web password set in {file}. All browsers are logged out.");
        return 0;
    }

    private static string ReadHidden(string prompt)
    {
        Console.Write(prompt);
        var text = new StringBuilder();
        for (var k = Console.ReadKey(intercept: true); k.Key != ConsoleKey.Enter; k = Console.ReadKey(intercept: true))
        {
            if (k.Key == ConsoleKey.Backspace)
            {
                text.Length = Math.Max(0, text.Length - 1);
            }
            else if (!char.IsControl(k.KeyChar))
            {
                text.Append(k.KeyChar);
            }
        }

        Console.WriteLine();
        return text.ToString();
    }
}
