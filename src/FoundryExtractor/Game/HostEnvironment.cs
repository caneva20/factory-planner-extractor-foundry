using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace FactoryPlannerExtractor.Game;

/// <summary>
/// Environment lookup that also sees the Linux host's variables. Wine hides them from the game, but the Linux root is
/// the <c>Z:</c> drive, so the host process environment is readable at <c>Z:/proc/self/environ</c>.
/// </summary>
internal static class HostEnvironment {
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Host = new(ReadHost);

    public static string? Get(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } own
            ? own
            : Host.Value.TryGetValue(name, out var value) ? value : null;

    private static IReadOnlyDictionary<string, string> ReadHost() {
        var variables = new Dictionary<string, string>();

        try {
            var text = Encoding.UTF8.GetString(File.ReadAllBytes("Z:/proc/self/environ"));

            foreach (var entry in text.Split('\0')) {
                var split = entry.IndexOf('=');

                if (split > 0) {
                    variables[entry.Substring(0, split)] = entry.Substring(split + 1);
                }
            }
        }
        catch (Exception) {
            // Not under Wine, or the host hides /proc: the caller reports the missing variable.
        }

        return variables;
    }
}
