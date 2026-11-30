using FactoryPlannerExtractor.Core;

namespace FactoryPlannerExtractor.Tests;

internal static class Fixtures {
    public static GameData Data(string version = "1.0.0.1", double smelterSpeed = 1, int plateTimeMs = 2000) => new(
        version,
        [
            new ItemInfo("_base_iron_ore", "Iron Ore", "iron_ore", null),
            new ItemInfo("_base_iron_plate", "Iron Plate", "iron_plate", null),
            new ItemInfo("_base_slag", "Slag", null, null),
            new ItemInfo("_base_smelter", "Smelter", "smelter", "_base_smelter_bo")
        ],
        [new ElementInfo("_base_water", "Water", "water")],
        [
            new RecipeInfo("_base_iron_plate", "Iron Plate", "iron_plate", plateTimeMs, ["smelting"],
                [new StackInfo("_base_iron_ore", 2, 1), new StackInfo("_base_water", 1, 1)],
                [new StackInfo("_base_iron_plate", 1, 1), new StackInfo("_base_slag", 1, 0.05)]),
            new RecipeInfo("_base_hand_only", "Hand Only", null, 1000, ["hand"], [],
                [new StackInfo("_base_iron_plate", 1, 1)]),
            new RecipeInfo("_base_no_output", "No Output", null, 1000, ["smelting"], [],
                [new StackInfo("_base_slag", 1, 0)])
        ],
        [
            new BuildingInfo("_base_smelter_bo", "Producer", [new FamilyInfo(FamilyKind.Producer, "smelting", smelterSpeed)]),
            new BuildingInfo("_base_wall", "Wall", [])
        ],
        [new CraftingTagInfo("smelting", "Smelting")]
    );

    public static byte[]? Png(string identifier) => identifier == "iron_plate" ? [1, 2, 3] : null;

    public static ExportRequest Request(string root, GameData data, string variant = "Vanilla", string stamp = "stamp") => new(
        root, "test-source", "Test source", "foundry", "FOUNDRY", $"Version {data.Version}", variant, "minute", stamp, data, Png
    );
}
