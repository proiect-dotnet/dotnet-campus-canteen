using dotnet_campus_canteen.Domain.Allergens;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Students;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Allergens;

public sealed class CustomAllergensAndDietaryTagsTests
{
    [Fact]
    public void Given_CustomAllergensWithSpacesAndMixedCase_When_Validating_Then_NormalizesAndDeduplicatesCaseInsensitively()
    {
        var result = CustomAllergenRules.NormalizeAndValidate(["  Kiwi   proaspăt ", "KIWI PROASPĂT", "Coriandru"]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Equal("Kiwi proaspăt", "Coriandru");
    }

    [Theory]
    [InlineData("a")]
    [InlineData("   ")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 41 chars
    public void Given_InvalidLengthCustomAllergen_When_Validating_Then_Fails(string raw)
    {
        var result = CustomAllergenRules.NormalizeAndValidate([raw]);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidCustomAllergen");
    }

    [Fact]
    public void Given_StudentAndMenuItemWithCaseInsensitiveCustomAllergens_When_Matching_Then_FindsConflict()
    {
        var student = Student.Create(
            Guid.NewGuid(),
            "Ana",
            "Pop",
            "0711223344",
            [Allergen.Dairy],
            ["Kiwi"]).Value;

        var item = MenuItem.Create(
            Guid.NewGuid(),
            new Price(15m, Currency.RON),
            "Smoothie",
            ingredients: [Ingredient.Cheese],
            customAllergens: ["kiwi", "Ghimbir"]).Value;

        var conflicts = AllergenMatcher.FindConflicts(student, item);

        conflicts.Should().BeEquivalentTo(["Dairy", "kiwi"]);
    }

    [Fact]
    public void Given_RemovedIngredient_When_MatchingAllergens_Then_ExcludesRemovedIngredientAllergen()
    {
        var student = Student.Create(
            Guid.NewGuid(),
            "Ana",
            "Pop",
            "0711223344",
            [Allergen.Dairy],
            ["kiwi"]).Value;

        var item = MenuItem.Create(
            Guid.NewGuid(),
            new Price(15m, Currency.RON),
            "Salată",
            ingredients: [Ingredient.Cheese, Ingredient.Lettuce],
            customAllergens: ["Ghimbir"]).Value;

        var conflicts = AllergenMatcher.FindConflicts(student, item, [Ingredient.Cheese]);

        conflicts.Should().BeEmpty();
    }

    [Fact]
    public void Given_DietaryTagsWithAliasesAndDuplicates_When_Normalizing_Then_ReturnsCanonicalTags()
    {
        var result = DietaryTags.NormalizeAndValidate(["post", "fara lactoza", "Fără lactoză", "VEGAN"]);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Equal(DietaryTags.Post, DietaryTags.DairyFree, DietaryTags.Vegan);
    }

    [Fact]
    public void Given_UnknownDietaryTag_When_Normalizing_Then_FailsWithInvalidDietaryTag()
    {
        var result = DietaryTags.NormalizeAndValidate(["Keto"]);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidDietaryTag");
    }
}
