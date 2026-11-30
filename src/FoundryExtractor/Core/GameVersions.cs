using System.Collections.Generic;

namespace FactoryPlannerExtractor.Core;

/// <summary>Names the game's updates. Add a row when a new update changes the version prefix.</summary>
internal static class GameVersions {
    private static readonly KeyValuePair<string, string>[] Updates = [
        new("0.6.", "Update 5")
    ];

    public static string DisplayName(string version) {
        foreach (var update in Updates) {
            if (version.StartsWith(update.Key, System.StringComparison.Ordinal)) {
                return $"{update.Value} ({version})";
            }
        }

        return version;
    }
}
