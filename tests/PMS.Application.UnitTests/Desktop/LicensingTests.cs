using System.Security.Cryptography;
using PMS.SharedKernel.Licensing;

namespace PMS.Application.UnitTests.Desktop;

public class LicensingTests
{
    private static readonly ECDsa Seller = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private static readonly ActivationCode ThisPc = ActivationCode.FromComponents(["machine-guid", "board", "disk-serial"]);

    private static LicensePayload For(ActivationCode code, DateTime? expires = null) => new()
    {
        LicenseId = LicenseFile.NewLicenseId(), Customer = "محل الأمل", Machine = code.ComponentHashes,
        IssuedAt = DateTime.UtcNow, ExpiresAt = expires,
    };

    [Fact]
    public void TheActivationCode_ReadsBack_HoweverItIsTyped()
    {
        var text = ThisPc.ToString();
        Assert.StartsWith("PMS1-", text);
        Assert.True(ActivationCode.TryParse(text.ToLowerInvariant().Replace("-", " "), out var parsed));
        Assert.Equal(ThisPc.ComponentHashes, parsed!.ComponentHashes);
    }

    [Fact]
    public void AMistypedActivationCode_IsRejected_ByItsChecksum()
    {
        var text = ThisPc.ToString();
        var typo = text[..10] + (text[10] == 'A' ? 'B' : 'A') + text[11..];
        Assert.False(ActivationCode.TryParse(typo, out _));
        Assert.False(ActivationCode.TryParse("hello", out _));
    }

    [Fact]
    public void ASignedLicense_Verifies_AndAChangedOneDoesNot()
    {
        var text = LicenseFile.Sign(For(ThisPc), Seller);
        Assert.Equal("محل الأمل", LicenseFile.Verify(text, Seller)!.Customer);

        var otherSeller = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.Null(LicenseFile.Verify(text, otherSeller));
        Assert.Null(LicenseFile.Verify(text.Replace(text[15], text[15] == 'x' ? 'y' : 'x'), Seller));
        Assert.Null(LicenseFile.Verify("not json", Seller));
    }

    [Fact]
    public void ALicense_FitsWhenTwoOfTheThreePartsMatch()
    {
        var license = For(ThisPc);
        Assert.True(LicenseRules.FitsMachine(license, ThisPc));
        // A new disk: two parts still match.
        Assert.True(LicenseRules.FitsMachine(license, ActivationCode.FromComponents(["machine-guid", "board", "new-disk"])));
        // Another PC with the same motherboard model: only one part matches.
        Assert.False(LicenseRules.FitsMachine(license, ActivationCode.FromComponents(["other-guid", "board", "other-disk"])));
    }
}
