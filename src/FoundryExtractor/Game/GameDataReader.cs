using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using C3;
using FactoryPlannerExtractor.Core;

namespace FactoryPlannerExtractor.Game;

/// <summary>
/// Reads the loaded templates, including those other mods add or tweak. Recipe families follow
/// <c>BuildableObjectTemplate.onLoad</c>: only three building types activate a recipe whitelist, and each reads its
/// own fields.
/// </summary>
internal static class GameDataReader {
    private const double TicksPerSecond = 60;

    public static GameData Read(string version) {
        var items = Templates<ItemTemplate>()
            .Select(template => new ItemInfo(
                template.identifier,
                Text(template.name) ?? template.identifier,
                Text(template.icon_identifier),
                Text(template.buildableObjectIdentifer)
            ))
            .ToArray();

        var elements = Templates<ElementTemplate>()
            .Select(template => new ElementInfo(
                template.identifier,
                Text(template.name) ?? template.identifier,
                Text(template.icon_identifier)
            ))
            .ToArray();

        var templates = Templates<BuildableObjectTemplate>().ToArray();
        var itemNames = items.ToDictionary(item => item.Identifier, item => item.Name, StringComparer.Ordinal);
        var recipes = Templates<CraftingRecipe>().Select(ToRecipe)
            .Concat(templates.Where(HasMiningRecipe).Select(template => ToMiningRecipe(template, itemNames)))
            .ToArray();
        var buildings = templates.Select(ToBuilding).ToArray();
        var tags = Templates<CraftingTag>()
            .Select(template => new CraftingTagInfo(template.identifier, Text(template.name) ?? template.identifier))
            .ToArray();

        return new GameData(version, items, elements, recipes, buildings, tags);
    }

    private static IEnumerable<T> Templates<T>() where T : FoundryTemplate =>
        AssetManager.getAllAssetsOfTypeSlow<T>().OrderBy(template => template.identifier, StringComparer.Ordinal);

    private static RecipeInfo ToRecipe(CraftingRecipe recipe) => new(
        recipe.identifier,
        Text(recipe.name) ?? recipe.identifier,
        Text(recipe.icon_identifier),
        recipe.timeMs,
        (recipe.tags ?? Array.Empty<string>()).Select(Text).OfType<string>().ToArray(),
        Stacks(recipe.input_data, recipe.inputElemental_data),
        Stacks(recipe.output_data, recipe.outputElemental_data)
    );

    private static IReadOnlyList<StackInfo> Stacks(
        CraftingRecipe.CraftingRecipeItemInput[]? items,
        CraftingRecipe.CraftingRecipeElementalInput[]? elementals
    ) {
        var stacks = new List<StackInfo>();

        foreach (var item in items ?? Array.Empty<CraftingRecipe.CraftingRecipeItemInput>()) {
            if (Text(item.identifier) is { } identifier && item.amount > 0) {
                stacks.Add(new StackInfo(identifier, item.amount, Number(item.percentage_str) ?? 1));
            }
        }

        foreach (var elemental in elementals ?? Array.Empty<CraftingRecipe.CraftingRecipeElementalInput>()) {
            if (Text(elemental.identifier) is { } identifier && Number(elemental.amount_str) is > 0 and var amount) {
                stacks.Add(new StackInfo(identifier, amount, 1));
            }
        }

        return stacks;
    }

    private static bool IsEndlessMiner(BuildableObjectTemplate building) => building.type.ToString() == "EndlessMiner";

    private static bool HasMiningRecipe(BuildableObjectTemplate building) =>
        IsEndlessMiner(building) && Text(building.endlessMiner_outputTemplateIdentifier) is not null && building.endlessMiner_ticksPerItem > 0;

    private static string MiningRecipeIdentifier(BuildableObjectTemplate building) => building.identifier + "_mining";

    /// <summary>An endless miner yields one item every <c>endlessMiner_ticksPerItem</c> ticks, with no input.</summary>
    private static RecipeInfo ToMiningRecipe(BuildableObjectTemplate building, IReadOnlyDictionary<string, string> itemNames) {
        var output = Text(building.endlessMiner_outputTemplateIdentifier)!;

        if (!itemNames.TryGetValue(output, out var name)) {
            throw new InvalidDataException($"Endless miner '{building.identifier}' mines unknown item '{output}'.");
        }

        return new RecipeInfo(
            MiningRecipeIdentifier(building),
            name,
            null,
            (int) Math.Round(building.endlessMiner_ticksPerItem * 1000.0 / TicksPerSecond),
            Array.Empty<string>(),
            Array.Empty<StackInfo>(),
            new[] { new StackInfo(output, 1, 1) }
        );
    }

    private static BuildingInfo ToBuilding(BuildableObjectTemplate building) {
        var families = new List<FamilyInfo>();
        var type = building.type.ToString();

        switch (type) {
            case "Producer":
                AddFamilies(families, FamilyKind.Producer, building.producer_recipeType_tags, Number(building.producer_recipeTimeModifier_str));
                AddFixedFamily(families, building.producer_recipeType_fixed, Number(building.producer_recipeTimeModifier_str));
                break;
            case "AutoProducer":
                AddFamilies(families, FamilyKind.AutoProducer, new[] { building.autoProducer_recipeType_tag }, Number(building.autoProducer_recipeTimeModifier_str));
                break;
            case "ModularEntityProducer":
                AddFamilies(families, FamilyKind.ModularProducer, building.modularProducer_recipeType_tags, Number(building.modularProducer_recipeTimeModifier_str));
                AddFixedFamily(families, building.modularProducer_fixedCraftingRecipeIdentifier, Number(building.modularProducer_recipeTimeModifier_str));
                break;
            case "EndlessMiner" when HasMiningRecipe(building):
                AddFixedFamily(families, MiningRecipeIdentifier(building), 1);
                break;
        }

        return new BuildingInfo(building.identifier, type, families, Number(building.energyConsumptionKW_str) is > 0 and var powerKw ? powerKw : 0);
    }

    private static void AddFixedFamily(ICollection<FamilyInfo> families, string? recipeIdentifier, double? speed) {
        if (Text(recipeIdentifier) is { } identifier) {
            families.Add(new FamilyInfo(FamilyKind.Fixed, identifier, speed is > 0 ? speed.Value : 1));
        }
    }

    private static void AddFamilies(ICollection<FamilyInfo> families, FamilyKind kind, string[]? tags, double? speed) {
        var names = (tags ?? Array.Empty<string>()).Select(Text).OfType<string>().ToArray();

        if (names.Length == 0) {
            return;
        }

        if (speed is not > 0) {
            throw new InvalidDataException($"{kind} family '{names[0]}' has no positive recipe time modifier.");
        }

        foreach (var tag in names) {
            families.Add(new FamilyInfo(kind, tag, speed.Value));
        }
    }

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value!.Trim();

    private static double? Number(string? value) =>
        double.TryParse(Text(value), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
}
