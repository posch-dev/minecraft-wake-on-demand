using McWod.App.Control;
using McWod.App.Uninstall;
using McWod.Core;
using McWod.Core.Config;
using McWod.Host.Install;

namespace McWod.App.Commands;

/// <summary>
/// Implements <c>mcwod uninstall</c>, which shows what goes, asks for the confirmation word and removes the server PC first, then this device.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static class UninstallCommand
{
    /// <summary>
    /// Runs the uninstall and reports the result on the console.
    /// </summary>
    /// <returns>
    /// A task with the exit code, where 1 means it was not fully removed.
    /// </returns>
    public static async Task<int> RunAsync()
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            return Fail("mcwod uninstall needs a terminal (docker: docker exec -it mcwod mcwod uninstall)");
        }

        // the binary alone counts too: an earlier uninstall may have stopped half way
        var installed = File.Exists(Installer.ServiceFile) || File.Exists(Installer.Binary);
        if (installed && !Environment.IsPrivilegedProcess)
        {
            return Fail("Run it as root: sudo mcwod uninstall");
        }

        var config = installed ? ConfigPaths.InstalledConfig : ConfigPaths.ConfigTarget();
        var installer = new Installer(new SystemHost(), Console.WriteLine);
        McWodConfig? cfg = null;
        try
        {
            cfg = File.Exists(config) ? ConfigLoader.Load(config) : null;
        }
        catch (ConfigException e)
        {
            return Fail($"Config error: {e.Message}\nThe server PC is only known from the config, fix it first. Nothing deleted.\n{DeviceCleanup.Real(config).OnlyHere}");
        }

        var mark = cfg is null ? null : new UninstallMark(Path.GetDirectoryName(Path.GetFullPath(config))!, cfg.Servers[0]);
        if (cfg is null || mark is { ServerDone: true })
        {
            return await DeviceOnlyAsync(installed, installer, config, mark).ConfigureAwait(false);
        }

        // installs from before the helper get it now
        if (installed && !installer.InstallHelper())
        {
            return 1;
        }

        return await BothAsync(ControlServer.ClientSocketPath(cfg.Control.Socket), installed).ConfigureAwait(false);
    }

    // never set up, or the server PC is done: no running McWOD needed
    private static async Task<int> DeviceOnlyAsync(bool installed, Installer installer, string config, UninstallMark? mark)
    {
        var device = DeviceCleanup.Real(config);
        if (mark is null)
        {
            Console.WriteLine("McWOD was never set up here, so no server PC is touched.");
        }
        else
        {
            Console.WriteLine("The server PC is done already.");
            PrintBackups(mark.Backups);
        }

        Print("This device:", device.Lines);
        if (!installed && device.Manual is { } manual)
        {
            Console.WriteLine($"\nMcWOD cannot remove itself here: {manual}");
            return 0;
        }

        if (!Confirmed())
        {
            return 1;
        }

        if (installed)
        {
            return installer.Uninstall();
        }

        Console.WriteLine("Removing McWOD from this device, this container ends now.");
        try
        {
            await device.RequestAsync(TimeProvider.System).ConfigureAwait(false);
        }
        catch (Exception e) when (e is BackendException or IOException or UnauthorizedAccessException)
        {
            return Fail(e.Message);
        }

        return 0;
    }

    private static async Task<int> BothAsync(string socket, bool installed)
    {
        try
        {
            Console.WriteLine("Asking the server PC what is there, a sleeping one is woken for it...");
            if (await AskAsync(socket, TimeSpan.FromHours(1), "uninstall-plan").ConfigureAwait(false) is not { } plan)
            {
                return 1;
            }

            Print("Server PC:", plan.ServerPlan ?? []);
            Print("This device:", plan.DevicePlan ?? []);
            if (plan.Manual is not null)
            {
                Console.WriteLine($"\nMcWOD cannot remove itself here. Once the server PC is done, {plan.Manual}");
            }

            if (!Confirmed() || await AskAsync(socket, TimeSpan.FromSeconds(10), "uninstall", UninstallFlow.Word).ConfigureAwait(false) is null)
            {
                return 1;
            }
        }
        catch (IOException e)
        {
            return Fail($"McWOD is not running, it is needed to reach the server PC ({e.Message}). Start it{(installed ? ": sudo systemctl start mcwod" : string.Empty)}. Nothing deleted.");
        }

        return await FollowAsync(socket, installed).ConfigureAwait(false);
    }

    private static async Task<int> FollowAsync(string socket, bool installed)
    {
        var shown = 0;
        var device = false;
        while (true)
        {
            await Task.Delay(500).ConfigureAwait(false);
            UninstallReply? r;
            try
            {
                r = await AskAsync(socket, TimeSpan.FromSeconds(10), "uninstall-status").ConfigureAwait(false);
            }
            catch (IOException) when (device)
            {
                return await GoneAsync(installed).ConfigureAwait(false);
            }
            catch (IOException e)
            {
                return Fail($"McWOD stopped meanwhile ({e.Message}). The server PC goes on alone, start McWOD and run this again.");
            }

            if (r is null)
            {
                return 1;
            }

            foreach (var s in r.Steps.Skip(shown))
            {
                Console.WriteLine("  " + s);
            }

            shown = r.Steps.Length;
            if (r.Phase == "failed")
            {
                return Fail(r.Reason ?? "failed");
            }

            // now, a container takes this command down with it
            if (r.Phase is "device" or "manual" && !device)
            {
                device = true;
                PrintBackups(r.Backups);
            }

            if (r.Phase == "manual")
            {
                Console.WriteLine($"\nThe server PC is done. For the rest {r.Manual}");
                return 0;
            }
        }
    }

    // McWOD is stopped, the helper goes on and removes itself last
    private static async Task<int> GoneAsync(bool installed)
    {
        for (var i = 0; installed && File.Exists(Installer.HelperScript); i++)
        {
            if (i == 120)
            {
                return Fail("The helper is not done, see: journalctl -u mcwod-helper. Run sudo /opt/mcwod/mcwod uninstall again.");
            }

            await Task.Delay(1000).ConfigureAwait(false);
        }

        Console.WriteLine("\nMcWOD is removed.");
        return 0;
    }

    private static bool Confirmed()
    {
        Console.Write($"\nThis cannot be undone. Type {UninstallFlow.Word} to go on: ");
        if (Console.ReadLine()?.Trim() == UninstallFlow.Word)
        {
            return true;
        }

        Fail("Nothing deleted.");
        return false;
    }

    // null after the error message
    private static async Task<UninstallReply?> AskAsync(string socket, TimeSpan timeout, string cmd, params string[] args)
    {
        var reply = await ControlClient.SendAsync(socket, new ControlRequest { Cmd = cmd, Args = args }, timeout).ConfigureAwait(false);
        if (reply is UninstallReply { Ok: true } r)
        {
            return r;
        }

        Fail(reply.Error ?? "no answer");
        return null;
    }

    private static void PrintBackups(Dictionary<string, string> backups) =>
        Print("Backups that stay on the server PC:", backups.Count == 0 ? ["none"] : backups.Select(b => $"{b.Key}: {b.Value}"));

    private static void Print(string title, IEnumerable<string> lines)
    {
        Console.WriteLine($"\n{title}");
        foreach (var l in lines)
        {
            Console.WriteLine("  " + l);
        }
    }

    private static int Fail(string text)
    {
        Console.Error.WriteLine(text);
        return 1;
    }
}
