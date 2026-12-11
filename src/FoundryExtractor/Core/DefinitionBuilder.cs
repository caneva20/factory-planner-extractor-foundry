using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FactoryPlannerExtractor.Core;

internal sealed record BuildResult(
    DefinitionDocument Definition,
    IReadOnlyList<SkippedRecipe> Skipped,
    IReadOnlyList<IconFile> Icons,
    int UnusedMachines
);

internal sealed record SkippedRecipe(string Identifier, string Name, string Reason);

internal sealed record BuildOptions(string GameId, string VariantId, int Revision, string RateUnit);

/// <summary>
/// Maps the game's data onto the definition contract. Fluids become items, output chance is folded into the
/// amount, and a building that crafts several families at different speeds stays one machine with a speed per family.
/// A building's power consumption becomes the draw of its machine, in watts of a single electricity item.
/// </summary>
internal static class DefinitionBuilder {
    private const string PowerItemIdentifier = "electricity";
    private const string PowerUnit = "W";
    private const double WattsPerKilowatt = 1000;

    public static BuildResult Build(GameData data, BuildOptions options, IconResolver icons) {
        var itemInfos = data.Items
            .Concat(data.Elements.Select(element => new ItemInfo(element.Identifier, element.Name, element.IconIdentifier, null)))
            .ToDictionary(item => item.Identifier, item => item, StringComparer.Ordinal);
        var placingItems = data.Items
            .Where(item => item.BuildableObjectIdentifier is not null)
            .GroupBy(item => item.BuildableObjectIdentifier!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        var machines = BuildMachines(data.Buildings, placingItems);
        var itemSlugs = new SlugMap();
        var recipeSlugs = new SlugMap();
        var recipes = new List<RecipeDraft>();
        var skipped = new List<SkippedRecipe>();

        foreach (var recipe in data.Recipes.OrderBy(recipe => recipe.Identifier, StringComparer.Ordinal)) {
            var crafting = machines
                .Where(machine => machine.Tags.Overlaps(recipe.Tags) || machine.FixedRecipes.Contains(recipe.Identifier))
                .ToArray();
            var machineIds = crafting.Select(machine => machine.Id).ToArray();

            if (machineIds.Length == 0) {
                skipped.Add(new SkippedRecipe(recipe.Identifier, recipe.Name, "no machine crafts it"));
                continue;
            }

            var outputs = ToStacks(recipe.Outputs, itemSlugs, itemInfos, keepChance: true);

            if (outputs.Count == 0) {
                skipped.Add(new SkippedRecipe(recipe.Identifier, recipe.Name, "no deterministic output"));
                continue;
            }

            if (recipe.TimeMs <= 0) {
                skipped.Add(new SkippedRecipe(recipe.Identifier, recipe.Name, "no crafting time"));
                continue;
            }

            var id = recipeSlugs.Add(recipe.Identifier);

            recipes.Add(new RecipeDraft(
                id,
                recipe.Name,
                recipe.IconIdentifier,
                FamiliesOf(recipe, crafting),
                machineIds,
                Round(recipe.TimeMs / 1000.0),
                ToStacks(recipe.Inputs, itemSlugs, itemInfos, keepChance: false),
                outputs
            ));
        }

        var usedMachineIds = recipes.SelectMany(recipe => recipe.MachineIds).ToHashSet(StringComparer.Ordinal);
        var usedItems = recipes
            .SelectMany(recipe => recipe.Inputs.Concat(recipe.Outputs))
            .Select(stack => stack.ItemId)
            .ToHashSet(StringComparer.Ordinal);
        var keptMachines = machines.Where(machine => usedMachineIds.Contains(machine.Id)).ToArray();
        var powerItemId = keptMachines.Any(machine => machine.PowerKw > 0) ? itemSlugs.Add(PowerItemIdentifier) : null;
        var itemsById = itemInfos.Keys
            .Select(identifier => (Identifier: identifier, Id: itemSlugs.Find(identifier)))
            .Where(pair => pair.Id is not null)
            .ToDictionary(pair => pair.Id!, pair => itemInfos[pair.Identifier], StringComparer.Ordinal);

        var definition = new DefinitionDocument(
            1,
            options.Revision,
            new GameReference(options.GameId, data.Version, options.VariantId),
            options.RateUnit,
            usedItems
                .Select(id => new ItemDefinition(id, itemsById[id].Name, icons.ForItem(id, itemsById[id].IconIdentifier)))
                .Concat(powerItemId is null ? [] : [new ItemDefinition(powerItemId, "Electricity", null, PowerUnit)])
                .OrderBy(item => item.Id, StringComparer.Ordinal)
                .ToArray(),
            keptMachines
                .Select(machine => new MachineDefinition(
                    machine.Id,
                    machine.Name,
                    icons.ForMachine(machine.Id, machine.IconIdentifier),
                    machine.Speed,
                    machine.FamilySpeeds,
                    powerItemId is not null && machine.PowerKw > 0
                        ? new MachinePower(powerItemId, Round(machine.PowerKw * WattsPerKilowatt))
                        : null
                ))
                .ToArray(),
            recipes
                .OrderBy(recipe => recipe.Id, StringComparer.Ordinal)
                .Select(recipe => new RecipeDefinition(
                    recipe.Id,
                    recipe.Name,
                    icons.ForRecipe(recipe.Id, recipe.IconIdentifier),
                    recipe.Families,
                    recipe.MachineIds,
                    recipe.Duration,
                    recipe.Inputs,
                    recipe.Outputs
                ))
                .ToArray()
        );

        return new BuildResult(definition, skipped, icons.Files, machines.Count - keptMachines.Length);
    }

    private static IReadOnlyList<MachineCandidate> BuildMachines(
        IReadOnlyList<BuildingInfo> buildings,
        IReadOnlyDictionary<string, ItemInfo> placingItems
    ) {
        var machines = new List<MachineCandidate>();
        var usedIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var building in buildings) {
            if (building.Families.Count == 0) {
                continue;
            }

            var buildingId = Naming.Slug(building.Identifier);
            var placingItem = placingItems.TryGetValue(building.Identifier, out var item) ? item : null;
            var baseName = placingItem?.Name ?? building.Identifier;

            var baseSpeed = building.Families
                .GroupBy(family => family.Speed)
                .OrderByDescending(group => group.Any(family => family.Kind == FamilyKind.Producer))
                .ThenByDescending(group => group.Count(family => family.Kind != FamilyKind.Fixed))
                .ThenBy(group => group.Key)
                .First().Key;
            var speedsByFamily = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var family in building.Families) {
                var key = FamilyKey(family);
                if (speedsByFamily.TryGetValue(key, out var known) && known != family.Speed) {
                    throw new InvalidDataException($"Building '{building.Identifier}' crafts family '{key}' at different speeds.");
                }
                speedsByFamily[key] = family.Speed;
            }
            var hasSeveralSpeeds = speedsByFamily.Values.Distinct().Count() > 1;
            machines.Add(new MachineCandidate(
                UniqueId(buildingId),
                baseName,
                placingItem?.IconIdentifier,
                baseSpeed,
                hasSeveralSpeeds ? speedsByFamily : new Dictionary<string, double>(),
                new HashSet<string>(building.Families.Where(family => family.Kind != FamilyKind.Fixed).Select(family => family.Tag), StringComparer.Ordinal),
                new HashSet<string>(building.Families.Where(family => family.Kind == FamilyKind.Fixed).Select(family => family.Tag), StringComparer.Ordinal),
                building.PowerKw
            ));
        }

        return machines;

        string UniqueId(string candidate) {
            var id = candidate;
            var index = 2;

            while (!usedIds.Add(id)) {
                id = $"{candidate}-{index++}";
            }

            return id;
        }
    }

    private static string FamilyKey(FamilyInfo family) =>
        family.Kind == FamilyKind.Fixed ? $"fixed-{Naming.Slug(family.Tag)}" : Naming.Slug(family.Tag);

    /// <summary>The recipe's families that a crafting machine lists a speed for.</summary>
    private static IReadOnlyList<string> FamiliesOf(RecipeInfo recipe, IEnumerable<MachineCandidate> crafting) =>
        crafting
            .SelectMany(machine => recipe.Tags.Where(machine.Tags.Contains).Select(Naming.Slug)
                .Concat(machine.FixedRecipes.Contains(recipe.Identifier) ? [$"fixed-{Naming.Slug(recipe.Identifier)}"] : []))
            .Where(family => crafting.Any(machine => machine.FamilySpeeds.ContainsKey(family)))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(family => family, StringComparer.Ordinal)
            .ToArray();

    private static IReadOnlyList<StackDefinition> ToStacks(
        IReadOnlyList<StackInfo> stacks,
        SlugMap itemSlugs,
        IReadOnlyDictionary<string, ItemInfo> itemInfos,
        bool keepChance
    ) {
        var merged = new Dictionary<string, List<StackInfo>>(StringComparer.Ordinal);

        foreach (var stack in stacks) {
            if (!itemInfos.ContainsKey(stack.Identifier)) {
                throw new InvalidDataException($"Recipe references unknown item '{stack.Identifier}'.");
            }

            var id = itemSlugs.Add(stack.Identifier);

            if (!merged.TryGetValue(id, out var entries)) {
                merged[id] = entries = [];
            }

            entries.Add(stack);
        }

        return merged
            .Where(entry => entry.Value.Any(stack => stack.Fraction > 0))
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => ToStack(entry.Key, entry.Value, keepChance))
            .ToArray();
    }

    /// <summary>
    ///     Keeps the chance when every entry for the item shares it. Entries with different chances, and all inputs,
    ///     fold into their expected amount.
    /// </summary>
    private static StackDefinition ToStack(string itemId, IReadOnlyList<StackInfo> entries, bool keepChance) {
        var chance = entries[0].Fraction;

        if (keepChance && chance < 1 && entries.All(entry => entry.Fraction == chance)) {
            return new StackDefinition(itemId, Round(entries.Sum(entry => entry.Amount)), Round(chance));
        }

        return new StackDefinition(itemId, Round(entries.Sum(entry => entry.Amount * entry.Fraction)));
    }

    private static double Round(double value) => Math.Round(value, 6);

    private sealed record RecipeDraft(
        string Id,
        string Name,
        string? IconIdentifier,
        IReadOnlyList<string> Families,
        IReadOnlyList<string> MachineIds,
        double Duration,
        IReadOnlyList<StackDefinition> Inputs,
        IReadOnlyList<StackDefinition> Outputs
    );

    private sealed record MachineCandidate(
        string Id,
        string Name,
        string? IconIdentifier,
        double Speed,
        IReadOnlyDictionary<string, double> FamilySpeeds,
        HashSet<string> Tags,
        HashSet<string> FixedRecipes,
        double PowerKw
    );
}
