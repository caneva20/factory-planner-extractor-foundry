using C3.ModKit;

namespace FactoryPlannerExtractor.Game;

[ModSettingGroup, ModSettingIdentifier("Factory Planner Extractor")]
public static class Config {
    [ModSettingIdentifier("Export on startup")]
    public static ModSetting<bool> ExportOnStartup = true;

    [ModSettingIdentifier("Export even when up to date")]
    public static ModSetting<bool> ForceExport = false;

    [ModSettingIdentifier("Variant name (blank for automatic)")]
    public static ModSetting<string> VariantName = "";

    [ModSettingIdentifier("Output folder (blank for automatic)")]
    public static ModSetting<string> OutputFolder = "";
}
