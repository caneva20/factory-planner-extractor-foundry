using System.Collections.Generic;
using System.Linq;

namespace FactoryPlannerExtractor.Core;

internal sealed record DefinitionDocument(
    int SchemaVersion,
    int Revision,
    GameReference Game,
    string RateUnit,
    IReadOnlyList<ItemDefinition> Items,
    IReadOnlyList<MachineDefinition> Machines,
    IReadOnlyList<RecipeDefinition> Recipes
);

internal sealed record GameReference(string Id, string Version, string Variant);

internal sealed record ItemDefinition(string Id, string Name, string? Icon);

internal sealed record MachineDefinition(string Id, string Name, string? Icon, double Speed);

internal sealed record RecipeDefinition(
    string Id,
    string Name,
    string? Icon,
    IReadOnlyList<string> MachineIds,
    double Duration,
    IReadOnlyList<StackDefinition> Inputs,
    IReadOnlyList<StackDefinition> Outputs
);

internal sealed record StackDefinition(string ItemId, double Amount, double Chance = 1);

internal static class DefinitionJson {
    public const string OutputChanceFeature = "outputChance";

    public static byte[] Serialize(DefinitionDocument definition) => Json.ToBytes(WithFeatures(definition, new JsonObject {
        ["schemaVersion"] = definition.SchemaVersion,
        ["revision"] = definition.Revision,
        ["game"] = new JsonObject {
            ["id"] = definition.Game.Id,
            ["version"] = definition.Game.Version,
            ["variant"] = definition.Game.Variant
        },
        ["rateUnit"] = definition.RateUnit,
        ["items"] = definition.Items.Select(item => (object?) Named(item.Id, item.Name, item.Icon)).ToList(),
        ["machines"] = definition.Machines.Select(machine => (object?) Named(machine.Id, machine.Name, machine.Icon, ("speed", machine.Speed))).ToList(),
        ["recipes"] = definition.Recipes.Select(recipe => (object?) Named(
            recipe.Id,
            recipe.Name,
            recipe.Icon,
            ("machineIds", recipe.MachineIds.Cast<object?>().ToList()),
            ("duration", recipe.Duration),
            ("inputs", Stacks(recipe.Inputs)),
            ("outputs", Stacks(recipe.Outputs))
        )).ToList()
    }));

    private static JsonObject WithFeatures(DefinitionDocument definition, JsonObject node) {
        if (definition.Recipes.Any(recipe => recipe.Outputs.Any(stack => stack.Chance < 1))) {
            node["requiredFeatures"] = new List<object?> { OutputChanceFeature };
        }

        return node;
    }

    private static JsonObject Named(string id, string name, string? icon, params (string Key, object? Value)[] more) {
        var node = new JsonObject { ["id"] = id, ["name"] = name };

        if (icon is not null) {
            node["icon"] = icon;
        }

        foreach (var (key, value) in more) {
            node[key] = value;
        }

        return node;
    }

    private static List<object?> Stacks(IReadOnlyList<StackDefinition> stacks) =>
        stacks.Select(stack => (object?) Stack(stack)).ToList();

    private static JsonObject Stack(StackDefinition stack) {
        var node = new JsonObject { ["itemId"] = stack.ItemId, ["amount"] = stack.Amount };

        if (stack.Chance < 1) {
            node["chance"] = stack.Chance;
        }

        return node;
    }
}
