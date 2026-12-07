using FactoryPlannerExtractor.Core;

namespace FactoryPlannerExtractor.Tests;

public sealed class DefinitionBuilderTests {
    private static BuildResult Build(GameData? data = null) => DefinitionBuilder.Build(
        data ?? Fixtures.Data(),
        new BuildOptions("foundry", "vanilla", 1, "minute"),
        new IconResolver("icons/vanilla", Fixtures.Png)
    );

    [Fact]
    public void MapsFluidsToItemsAndKeepsOutputChance() {
        var definition = Build().Definition;
        var recipe = Assert.Single(definition.Recipes);

        Assert.Equal("base-iron-plate", recipe.Id);
        Assert.Equal(2, recipe.Duration);
        Assert.Contains(recipe.Inputs, stack => stack is { ItemId: "base-water", Amount: 1 });
        Assert.Contains(recipe.Outputs, stack => stack is { ItemId: "base-slag", Amount: 1, Chance: 0.05 });
    }

    [Fact]
    public void NamesAMachineAfterTheItemThatPlacesIt() {
        var machine = Assert.Single(Build().Definition.Machines);

        Assert.Equal("Smelter", machine.Name);
        Assert.Equal(["base-smelter-bo"], Build().Definition.Recipes[0].MachineIds);
    }

    [Fact]
    public void SkipsRecipesNoMachineCraftsOrThatHaveNoOutput() {
        var skipped = Build().Skipped;

        Assert.Equal(["no machine crafts it", "no deterministic output"], skipped.Select(entry => entry.Reason));
    }

    [Fact]
    public void OnlyEmitsItemsAKeptRecipeUses() {
        var items = Build().Definition.Items.Select(item => item.Id);

        Assert.DoesNotContain("base-smelter", items);
    }

    [Fact]
    public void WritesIconsOnlyForIdentifiersTheRendererKnows() {
        var result = Build();

        Assert.Equal("icons/vanilla/items/base-iron-plate.png", result.Definition.Items.Single(item => item.Id == "base-iron-plate").Icon);
        Assert.Null(result.Definition.Items.Single(item => item.Id == "base-slag").Icon);
        Assert.All(result.Icons, icon => Assert.StartsWith("icons/vanilla/", icon.Path));
    }

    [Fact]
    public void RefusesIdentifiersThatMapToTheSameId() {
        var data = Fixtures.Data() with {
            Items = [new ItemInfo("a_b", "A", null, null), new ItemInfo("a-b", "B", null, null)],
            Recipes = [new RecipeInfo("r", "R", null, 1000, ["smelting"], [new StackInfo("a_b", 1, 1)], [new StackInfo("a-b", 1, 1)])]
        };

        Assert.Throws<InvalidOperationException>(() => Build(data));
    }

    [Fact]
    public void SplitsABuildingIntoOneMachinePerCraftSpeed() {
        var data = Fixtures.Data() with {
            Buildings = [new BuildingInfo("_base_smelter_bo", "Producer", [
                new FamilyInfo(FamilyKind.Producer, "smelting", 1),
                new FamilyInfo(FamilyKind.Producer, "hand", 2)
            ])]
        };

        var machines = Build(data).Definition.Machines;

        Assert.Equal(["base-smelter-bo", "base-smelter-bo-hand"], machines.Select(machine => machine.Id));
        Assert.Equal("Smelter (hand)", machines[1].Name);
    }

    [Fact]
    public void FoldsMixedChancesAndInputChancesIntoTheAmount() {
        var data = Fixtures.Data() with {
            Recipes = [new RecipeInfo("r", "R", null, 1000, ["smelting"],
                [new StackInfo("_base_iron_ore", 2, 0.5)],
                [new StackInfo("_base_iron_plate", 1, 1), new StackInfo("_base_slag", 1, 0.5), new StackInfo("_base_slag", 2, 0.25)])]
        };

        var recipe = Assert.Single(Build(data).Definition.Recipes);

        Assert.Equal(new StackDefinition("base-iron-ore", 1), Assert.Single(recipe.Inputs));
        Assert.Contains(recipe.Outputs, stack => stack == new StackDefinition("base-slag", 1));
    }

    [Fact]
    public void ListsOutputChanceAsARequiredFeatureOnlyWhenUsed() {
        var withChance = System.Text.Encoding.UTF8.GetString(DefinitionJson.Serialize(Build().Definition));
        var without = System.Text.Encoding.UTF8.GetString(DefinitionJson.Serialize(Build().Definition with {
            Recipes = [.. Build().Definition.Recipes.Select(recipe => recipe with {
                Outputs = [.. recipe.Outputs.Select(stack => stack with { Chance = 1 })]
            })]
        }));

        Assert.Contains("\"outputChance\"", withChance);
        Assert.Contains("\"chance\"", withChance);
        Assert.DoesNotContain("requiredFeatures", without);
    }
}
