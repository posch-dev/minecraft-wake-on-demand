using System.Globalization;
using System.Runtime.InteropServices;
using McWod.Core.Config;

namespace McWod.App.Export;

/// <summary>
/// Holds the top of an export file, which is the whole setup with private values already hidden, plus the censor for the lines below.
/// </summary>
/// <param name="Lines">The header lines.</param>
/// <param name="Censor">The censor for the log or console lines.</param>
public sealed record ExportHead(IReadOnlyList<string> Lines, Censor Censor)
{
    private const string Asleep = "unknown (server asleep)";
    private const string Secret = "set";

    /// <summary>
    /// Builds the comment header of an exported config, with the server facts and the running version.
    /// </summary>
    /// <param name="config">The current configuration.</param>
    /// <param name="facts">The facts the server PC reported.</param>
    /// <param name="version">The McWOD version.</param>
    /// <param name="now">The time of the export.</param>
    /// <param name="view">The description of what is in the file, like "filter wake, level info".</param>
    /// <returns>
    /// The header together with its censor.
    /// </returns>
    public static ExportHead Build(McWodConfig config, ExportFacts facts, string version, DateTimeOffset now, string view)
    {
        var s = config.Servers.FirstOrDefault() ?? new ServerConfig();
        var hooks = config.Webhooks.Count(w => w.Enabled);
        var known = new List<string?> { s.Ip, s.Mac, s.Ssh.User, config.Transfer.Host, Environment.MachineName, Environment.UserName };
        known.AddRange(config.Watcher.AllowedHostnames);
        known.Add(config.DuckDns.Domain);
        known.AddRange(config.Webhooks.Select(w => Uri.TryCreate(w.Url, UriKind.Absolute, out var u) ? u.Host : null));
        var censor = new Censor(known);
        string[] lines =
        [
            "McWOD export",
            $"Exported       {now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)}",
            $"Contents       {censor.Apply(view)}",
            string.Empty,
            "-- McWOD --",
            $"Version        {version}",
            $"System         {RuntimeInformation.OSDescription} / {RuntimeInformation.OSArchitecture}",
            $"Runtime        {RuntimeInformation.FrameworkDescription}",
            $"Transfer host  {(config.Transfer.Host.Length > 0 ? "set" : "none")}",
            $"Port           {config.Watcher.ListenPort}",
            $"Web            port {config.Web.Port}, {config.Web.ReachableFrom}{(config.Web.LocalOnly() || config.Web.RequirePassword ? string.Empty : ", no password")}",
            $"Log level      {config.Log.Level}",
            string.Empty,
            "-- Server PC --",
            "Backend        SSH + Docker (container " + s.ContainerName + ")",
            $"LAN address    {Censor.Hidden}",
            $"MAC address    {Censor.Hidden}",
            $"SSH user       {Censor.Hidden}",
            $"Minecraft      {Join(facts.Type, facts.Version)}",
            $"RAM            {(facts.RamGb is { } g ? g + " GB" : Asleep)}",
            $"State          {facts.State ?? "unknown"}",
            $"Schedule       on {Or(ScheduleText.Format(s.Schedules, "on"), "-")}, off {Or(ScheduleText.Format(s.Schedules, "off"), "-")}",
            $"Sleep          {(s.Sleep.Enabled ? $"{s.Sleep.Mode} after {s.Sleep.IdleMinutes} min without players" : "off")}",
            string.Empty,
            "-- World --",
            $"Active world   {facts.World ?? Asleep}",
            $"Size           {(facts.WorldBytes is { } b ? Size(b) : Asleep)}",
            $"Seed           {(facts.World is null ? Asleep : Or(facts.Seed, "unknown (random)"))}",
            $"Fingerprint    {(facts.WorldHash is { } h ? h + " (SHA-256 of level.dat, first 12 hex)" : Asleep)}",
            string.Empty,
            "-- Settings --",
            $"DuckDNS        {(config.DuckDns.Enabled ? "on, domain " + Censor.Hidden + ", token " + Secret : "off")}",
            $"Webhooks       {hooks} on, URLs and tokens {Secret}",
            $"Rate limit     {(config.Watcher.RateLimit.Enabled ? config.Watcher.RateLimit.MaxPerMinute + "/min" : "off")}",
            $"Disk warning   below {s.Disk.MinPercent}% or {s.Disk.MinGb} GB",
            $"Wake lists     {s.WakeList.Count} allowed, {s.WakeBlacklist.Count} blocked",
            $"Hostnames      {config.Watcher.AllowedHostnames.Count} allowed",
            string.Empty,
        ];
        return new ExportHead(lines, censor);
    }

    private static string Join(string? type, string? version) => type is null && version is null ? Asleep : $"{type ?? "?"} {version ?? "?"}".Trim();

    private static string Or(string? text, string fallback) => string.IsNullOrWhiteSpace(text) ? fallback : text;

    private static string Size(long bytes) => bytes >= 1 << 30 ? $"{bytes / (double)(1 << 30):0.0} GB" : $"{bytes / (double)(1 << 20):0} MB";
}
