using PMS.Application.Features.ProductManagement.Common;
using PMS.Application.Features.ProductManagement.CreateCategory;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Catalog;

/// <summary>A new category with attributes: labels in any script, keys from the labels, duplicates and limits refused.</summary>
public class CreateCategoryValidationTests
{
    private static FluentValidation.Results.ValidationResult Validate(params NewCategoryAttribute[] attributes)
        => new CreateCategoryCommandValidator().Validate(new CreateCategoryCommand("مشروبات", attributes));

    [Fact]
    public void ArabicAndLatinLabels_Pass_WithKeysFromTheLabels()
    {
        Assert.True(Validate(new("الحجم"), new(" النكهة "), new("Pack Size", "pack")).IsValid);
        Assert.Equal("النكهة", CreateCategoryCommandValidator.KeyOf(new(" النكهة ")));
        Assert.Equal("packsize", CreateCategoryCommandValidator.KeyOf(new("Pack Size")));
        Assert.Equal("pack", CreateCategoryCommandValidator.KeyOf(new("Pack Size", "pack")));
    }

    [Fact]
    public void NoAttributes_IsStillValid()
    {
        Assert.True(new CreateCategoryCommandValidator().Validate(new CreateCategoryCommand("Tops")).IsValid);
        Assert.True(Validate().IsValid);
    }

    [Fact]
    public void TwoLabelsWithTheSameKey_AreADuplicate()
    {
        var error = Assert.Single(Validate(new("Size"), new("size ")).Errors);
        Assert.Equal(ErrorCodes.Category.DuplicateAttribute, error.ErrorCode);
        Assert.Equal("size", ((Dictionary<string, object?>)error.CustomState)["key"]);
    }

    [Fact]
    public void ALabelWithNoLettersOrDigits_HasNoKey()
        => Assert.Contains(Validate(new NewCategoryAttribute("!!!")).Errors, e => e.ErrorCode == ErrorCodes.Category.AttributeKeyRequired);

    [Fact]
    public void EmptyLabels_AndTooMany_AreRefused()
    {
        Assert.False(Validate(new NewCategoryAttribute("")).IsValid);
        var many = Enumerable.Range(1, CategoryLimits.MaxAttributesOnCreate + 1).Select(i => new NewCategoryAttribute($"a{i}")).ToArray();
        Assert.False(Validate(many).IsValid);
        Assert.True(Validate(many[..CategoryLimits.MaxAttributesOnCreate]).IsValid);
    }
}
