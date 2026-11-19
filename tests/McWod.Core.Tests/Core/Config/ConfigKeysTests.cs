using System.Collections;
using System.Reflection;
using McWod.Core.Config;

namespace McWod.Core.Tests.Config;

/// <summary>every config key is either live or reported as restart-only.</summary>
public sealed class ConfigKeysTests
{
    [Fact]
    public void EveryKeyIsLiveOrNeedsRestart()
    {
        var missing = new List<string>();
        foreach (var path in Leaves(typeof(McWodConfig), []))
        {
            var (a, b) = (Fresh(), Fresh());
            var (holder, prop) = Resolve(b, path);
            prop.SetValue(holder, Changed(prop.GetValue(holder), prop.PropertyType));
            var restart = ConfigReloader.RestartFields(a, b).Count > 0;
            ConfigReloader.ApplyLive(a, b);
            var (aHolder, _) = Resolve(a, path);
            var live = Same(prop.GetValue(aHolder), prop.GetValue(holder));
            if (!restart && !live)
            {
                missing.Add(string.Join('.', path.Select(p => p.Name)));
            }
        }

        Assert.Empty(missing);
    }

    private static McWodConfig Fresh() => new() { Servers = [new ServerConfig()] };

    // settable scalars and string lists, walking nested objects and servers[0]
    private static IEnumerable<PropertyInfo[]> Leaves(Type type, PropertyInfo[] prefix)
    {
        foreach (var p in type.GetProperties().Where(p => p.GetIndexParameters().Length == 0))
        {
            var path = prefix.Append(p).ToArray();
            var t = p.PropertyType;
            if (t == typeof(List<ServerConfig>))
            {
                foreach (var leaf in Leaves(typeof(ServerConfig), path))
                {
                    yield return leaf;
                }
            }
            else if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(List<string>))
            {
                if (p.CanWrite)
                {
                    yield return path;
                }
            }
            else if (t.IsClass && !typeof(IEnumerable).IsAssignableFrom(t))
            {
                foreach (var leaf in Leaves(t, path))
                {
                    yield return leaf;
                }
            }
            else if (t == typeof(List<WebhookConfig>) && p.CanWrite)
            {
                yield return path;
            }
        }
    }

    private static (object Holder, PropertyInfo Prop) Resolve(McWodConfig c, PropertyInfo[] path)
    {
        object holder = c;
        foreach (var p in path[..^1])
        {
            var v = p.GetValue(holder)!;
            holder = v is List<ServerConfig> l ? l[0] : v;
        }

        return (holder, path[^1]);
    }

    private static object Changed(object? v, Type t) => v switch
    {
        bool x => !x,
        int x => x + 1,
        long x => x + 1,
        double x => x + 1,
        string x => x + "x",
        List<string> x => new List<string>([.. x, "x"]),
        List<WebhookConfig> => new List<WebhookConfig> { new() },
        _ when t.IsEnum => Enum.GetValues(t).Cast<object>().First(e => !e.Equals(v)),
        _ => throw new NotSupportedException(t.Name),
    };

    private static bool Same(object? x, object? y) =>
        x is IList l && y is IList m ? l.Count == m.Count && l.Cast<object>().SequenceEqual(m.Cast<object>()) : Equals(x, y);
}
