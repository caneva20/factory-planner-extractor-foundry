using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using C3.ModKit;
using FactoryPlannerExtractor.Core;

namespace FactoryPlannerExtractor.Game;

/// <summary>
/// Summarizes what shapes the export: game build, language, variant, and every enabled mod's files. A mod's files
/// stand in for its version, which a mod does not have to declare.
/// </summary>
internal static class ExportStamp {
    public static string Compute(string version, string variantName) =>
        ExportGate.Stamp(Parts(version, variantName));

    private static IEnumerable<string> Parts(string version, string variantName) {
        yield return $"game {version}";
        yield return $"language {PoMgr.getCurrentLanguageTemplate().identifier}";
        yield return $"variant {variantName}";

        foreach (var mod in ModManager.getAllMods().Where(mod => mod.isEnabled).OrderBy(mod => mod.modInfo.identifier, StringComparer.Ordinal)) {
            yield return $"mod {mod.modInfo.identifier}";

            foreach (var file in Directory.EnumerateFiles(mod.sourceFolder, "*", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal)) {
                var info = new FileInfo(file);

                yield return $"{file.Substring(mod.sourceFolder.Length)}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
            }
        }
    }
}
