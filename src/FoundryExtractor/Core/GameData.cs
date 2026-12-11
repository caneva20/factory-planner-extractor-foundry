using System.Collections.Generic;

namespace FactoryPlannerExtractor.Core;

/// <summary>The game's data in the shape the definition builder reads, free of any game or Unity type.</summary>
internal sealed record GameData(
    string Version,
    IReadOnlyList<ItemInfo> Items,
    IReadOnlyList<ElementInfo> Elements,
    IReadOnlyList<RecipeInfo> Recipes,
    IReadOnlyList<BuildingInfo> Buildings,
    IReadOnlyList<CraftingTagInfo> Tags
);

internal sealed record ItemInfo(string Identifier, string Name, string? IconIdentifier, string? BuildableObjectIdentifier);

internal sealed record ElementInfo(string Identifier, string Name, string? IconIdentifier);

internal sealed record StackInfo(string Identifier, double Amount, double Fraction);

internal sealed record RecipeInfo(
    string Identifier,
    string Name,
    string? IconIdentifier,
    int TimeMs,
    IReadOnlyList<string> Tags,
    IReadOnlyList<StackInfo> Inputs,
    IReadOnlyList<StackInfo> Outputs
);

/// <summary>A recipe family a building can craft, with the speed it crafts that family at.</summary>
internal sealed record FamilyInfo(FamilyKind Kind, string Tag, double Speed);

internal enum FamilyKind {
    Producer,
    AutoProducer,
    ModularProducer,
    Fixed
}

/// <summary>A building that crafts recipes. <c>PowerKw</c> is its maximum power consumption, 0 when it draws none.</summary>
internal sealed record BuildingInfo(string Identifier, string Type, IReadOnlyList<FamilyInfo> Families, double PowerKw = 0);

internal sealed record CraftingTagInfo(string Identifier, string Name);
