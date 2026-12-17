namespace PMS.Application.Features.ProductManagement.GenerateInternalBarcode;

public static class BarcodeLimits
{
    /// <summary>
    /// Sequence numbers tried before giving up, when the ones issued are already typed in by hand
    /// on other items.
    /// </summary>
    public const int MaxGenerateAttempts = 20;
}
