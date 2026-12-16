using PMS.Application.Features.ProductManagement.GetMediaFile;
using PMS.SharedKernel.Common;

namespace PMS.Application.UnitTests.Catalog;

/// <summary>Only the exact shape storage writes passes; anything crafted is refused before the disk is touched.</summary>
public class MediaPathValidationTests
{
    private const string StoredName = "0123456789abcdef0123456789abcdef";

    private static List<string> Codes(string folder, Guid tenantId, string fileName)
        => new GetMediaFileQueryValidator().Validate(new GetMediaFileQuery(folder, tenantId, fileName))
            .Errors.Select(e => e.ErrorCode).ToList();

    [Theory]
    [InlineData(StoredName + ".png")]
    [InlineData(StoredName + ".webp")]
    [InlineData(StoredName)]
    public void StoredNames_AreValid(string fileName)
        => Assert.Empty(Codes("products", Guid.NewGuid(), fileName));

    [Theory]
    [InlineData("../appsettings.json")]
    [InlineData("..\\appsettings.json")]
    [InlineData("appsettings.json")]
    [InlineData(StoredName + ".png.exe")]
    [InlineData(StoredName + "/../x.png")]
    [InlineData("0123456789ABCDEF0123456789ABCDEF.png")]
    [InlineData(StoredName + ".")]
    [InlineData(StoredName + ".abcdefghij")]
    [InlineData(StoredName + ".png\n")]
    [InlineData("")]
    public void CraftedFileNames_AreRefused(string fileName)
        => Assert.Contains(ErrorCodes.Media.InvalidPath, Codes("products", Guid.NewGuid(), fileName));

    [Theory]
    [InlineData("..")]
    [InlineData("products/..")]
    [InlineData("")]
    public void CraftedFolders_AreRefused(string folder)
        => Assert.Contains(ErrorCodes.Media.InvalidPath, Codes(folder, Guid.NewGuid(), StoredName + ".png"));

    [Fact]
    public void AnEmptyTenant_IsRefused()
        => Assert.Contains(ErrorCodes.Media.InvalidPath, Codes("products", Guid.Empty, StoredName + ".png"));
}
