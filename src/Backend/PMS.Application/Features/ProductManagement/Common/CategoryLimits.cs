namespace PMS.Application.Features.ProductManagement.Common;

/// <summary>Request limits for categories.</summary>
public static class CategoryLimits
{
    /// <summary>Most attributes one "create category" request may carry (more can be added later, one by one).</summary>
    public const int MaxAttributesOnCreate = 10;
}
