using System;
using System.IO;
using System.Linq;
using FactoryPlannerExtractor.Core;
using HarmonyLib;
using UnityEngine;

namespace FactoryPlannerExtractor.Game;

/// <summary>Exports once at startup, after every mod's templates are loaded and the icon database is ready.</summary>
[HarmonyPatch(typeof(ResourceDB), nameof(ResourceDB.InitOnApplicationStart))]
internal static class ExportOnStartup {
    private const string SourceId = "factory-planner-extractor-foundry";

    [HarmonyPostfix]
    private static void Postfix() {
        if (!Config.ExportOnStartup.value) {
            return;
        }

        try {
            Run();
        }
        catch (Exception exception) {
            Debug.LogError($"[FactoryPlannerExtractor] Export failed: {exception}");
        }
    }

    private static string VariantName() {
        var configured = Config.VariantName.value;

        return string.IsNullOrWhiteSpace(configured) ? BuildInfo.isExperimental ? "Experimental" : "Vanilla" : configured.Trim();
    }

    private static void Run() {
        var started = DateTime.UtcNow;
        var version = File.ReadAllText(Path.Combine(Application.dataPath, "..", "version.txt")).Trim();
        var configured = Config.OutputFolder.value;
        var output = string.IsNullOrWhiteSpace(configured)
            ? DropFolder.Resolve(HostEnvironment.Get)
            : configured.Trim();

        var variant = VariantName();
        var stamp = ExportStamp.Compute(version, variant);

        if (!Config.ForceExport.value && ExportGate.IsCurrent(output, SourceId, "foundry", version, variant, stamp)) {
            Debug.Log($"[FactoryPlannerExtractor] Export is up to date for {version} / {variant}.");
            return;
        }

        var result = Exporter.Export(new ExportRequest(
            output,
            SourceId,
            "FOUNDRY (Factory Planner Extractor)",
            "foundry",
            "FOUNDRY",
            GameVersions.DisplayName(version),
            variant,
            "minute",
            stamp,
            GameDataReader.Read(version),
            IconRenderer.Render
        ));

        var definition = result.Build.Definition;
        Debug.Log(
            $"[FactoryPlannerExtractor] Exported {definition.Items.Count} items, {definition.Machines.Count} machines, "
            + $"{definition.Recipes.Count} recipes and {result.Build.Icons.Count} icons to {result.SourceFolder} "
            + $"(revision {result.Revision}, {(result.Changed ? "changed" : "unchanged")}, {(DateTime.UtcNow - started).TotalSeconds:0.0}s)."
        );

        foreach (var skipped in result.Build.Skipped) {
            Debug.Log($"[FactoryPlannerExtractor] Skipped recipe {skipped.Identifier}: {skipped.Reason}.");
        }
    }
}
