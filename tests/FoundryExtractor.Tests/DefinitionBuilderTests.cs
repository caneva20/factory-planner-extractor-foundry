using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    private static GameData SmelterWithTwoSpeeds() => Fixtures.Data() with {
        Buildings = [new BuildingInfo("_base_smelter_bo", "Producer", [
            new FamilyInfo(FamilyKind.Producer, "smelting", 1),
            new FamilyInfo(FamilyKind.Producer, "hand", 2)
        ])]
    };

    [Fact]
    public void KeepsABuildingWithSeveralCraftSpeedsAsOneMachine() {
        var definition = Build(SmelterWithTwoSpeeds()).Definition;
        var machine = Assert.Single(definition.Machines);

        Assert.Equal("base-smelter-bo", machine.Id);
        Assert.Equal("Smelter", machine.Name);
        Assert.Equal(1, machine.Speed);
        Assert.Equal(new Dictionary<string, double> { ["smelting"] = 1, ["hand"] = 2 }, machine.FamilySpeeds);
        Assert.Equal(["smelting"], definition.Recipes.Single(recipe => recipe.Id == "base-iron-plate").Families);
        Assert.Equal(["hand"], definition.Recipes.Single(recipe => recipe.Id == "base-hand-only").Families);
    }

    [Fact]
    public void ListsFamilySpeedsAsARequiredFeatureOnlyWhenUsed() {
        var with = System.Text.Encoding.UTF8.GetString(DefinitionJson.Serialize(Build(SmelterWithTwoSpeeds()).Definition));
        var without = System.Text.Encoding.UTF8.GetString(DefinitionJson.Serialize(Build().Definition));

        Assert.Contains("\"machineFamilySpeeds\"", with);
        Assert.Contains("\"familySpeeds\"", with);
        Assert.DoesNotContain("familySpeeds", without);
        Assert.DoesNotContain("\"families\"", without);
    }

    [Fact]
    public void GivesEachMachineTheSpeedOfTheFamilyItCrafts() {
        var data = Fixtures.Data() with {
            Recipes = [new RecipeInfo("_base_both", "Both", null, 1000, ["a", "b"], [], [new StackInfo("_base_iron_plate", 1, 1)])],
            Buildings = [
                new BuildingInfo("_base_x", "Producer", [new FamilyInfo(FamilyKind.Producer, "a", 2), new FamilyInfo(FamilyKind.Producer, "c", 1)]),
                new BuildingInfo("_base_y", "Producer", [new FamilyInfo(FamilyKind.Producer, "b", 1.5), new FamilyInfo(FamilyKind.Producer, "c", 1)])
            ]
        };
        var definition = Build(data).Definition;

        Assert.Equal(["a", "b"], Assert.Single(definition.Recipes).Families);
        Assert.Equal(2, definition.Machines.Single(machine => machine.Id == "base-x").FamilySpeeds["a"]);
        Assert.Equal(1.5, definition.Machines.Single(machine => machine.Id == "base-y").FamilySpeeds["b"]);
    }

    [Fact]
    public void RefusesAMachineThatCraftsOneRecipeAtDifferentFamilySpeeds() {
        var data = SmelterWithTwoSpeeds() with {
            Recipes = [new RecipeInfo("_base_both", "Both", null, 1000, ["smelting", "hand"], [], [new StackInfo("_base_iron_plate", 1, 1)])]
        };
        var definition = Build(data).Definition;

        Assert.Throws<InvalidDataException>(() => DefinitionValidator.Validate(definition, []));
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

    private static GameData PoweredSmelter() => Fixtures.Data() with {
        Buildings = [new BuildingInfo("_base_smelter_bo", "Producer", [new FamilyInfo(FamilyKind.Producer, "smelting", 1)], 150)]
    };

    [Fact]
    public void ExportsMachinePowerDrawInWattsOfAnElectricityItem() {
        var result = Build(PoweredSmelter());
        var definition = result.Definition;
        var electricity = definition.Items.Single(item => item.Unit is not null);

        Assert.Equal(new ItemDefinition("electricity", "Electricity", null, "W"), electricity);
        Assert.Equal(new MachinePower("electricity", 150000), Assert.Single(definition.Machines).Power);
        Assert.DoesNotContain(definition.Recipes.SelectMany(recipe => recipe.Inputs.Concat(recipe.Outputs)), stack => stack.ItemId == "electricity");
        DefinitionValidator.Validate(definition, result.Icons);
    }

    [Fact]
    public void ListsPowerAsARequiredFeatureOnlyWhenAMachineDrawsIt() {
        var with = System.Text.Encoding.UTF8.GetString(DefinitionJson.Serialize(Build(PoweredSmelter()).Definition));
        var without = System.Text.Encoding.UTF8.GetString(DefinitionJson.Serialize(Build().Definition));

        Assert.Contains("\"power\"", with);
        Assert.Contains("\"kind\":\"power\"", with.Replace(" ", ""));
        Assert.DoesNotContain("electricity", without);
        Assert.DoesNotContain("\"power\"", without);
    }

    [Fact]
    public void ExportsNoPowerItemWhenNoKeptMachineDrawsPower() {
        var data = PoweredSmelter() with {
            Buildings = [new BuildingInfo("_base_smelter_bo", "Producer", [new FamilyInfo(FamilyKind.Producer, "smelting", 1)], 0)]
        };

        var definition = Build(data).Definition;

        Assert.All(definition.Items, item => Assert.Null(item.Unit));
        Assert.Null(Assert.Single(definition.Machines).Power);
    }

    [Fact]
    public void RefusesARecipeThatListsItsMachinesPowerItemAsAnInput() {
        var definition = Build(PoweredSmelter()).Definition;
        var broken = definition with {
            Recipes = [definition.Recipes[0] with { Inputs = [new StackDefinition("electricity", 1)] }]
        };

        Assert.Throws<InvalidDataException>(() => DefinitionValidator.Validate(broken, []));
    }

    [Fact]
    public void KeepsAnInputlessFixedRecipeAsAnExtractor() {
        var data = Fixtures.Data() with {
            Recipes = [new RecipeInfo("_base_miner_mining", "Iron Ore", null, 6000, [], [], [new StackInfo("_base_iron_ore", 1, 1)])],
            Buildings = [new BuildingInfo("_base_smelter_bo", "EndlessMiner", [new FamilyInfo(FamilyKind.Fixed, "_base_miner_mining", 1)], 500)]
        };

        var definition = Build(data).Definition;
        var recipe = Assert.Single(definition.Recipes);

        Assert.Empty(recipe.Inputs);
        Assert.Equal(6, recipe.Duration);
        Assert.Equal(["base-smelter-bo"], recipe.MachineIds);
        Assert.Equal(500000, Assert.Single(definition.Machines).Power!.Rate);
    }
}
