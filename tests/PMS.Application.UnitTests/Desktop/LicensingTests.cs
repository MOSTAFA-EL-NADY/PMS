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
        Assert.Null(LicenseFile.Verify(text[..15] + (text[15] == 'x' ? 'y' : 'x') + text[16..], Seller));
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

    [Fact]
    public void ALicense_SaysWhyItFails_NotALicenseOrAnotherKey()
    {
        var text = LicenseFile.Sign(For(ThisPc), Seller);
        Assert.Equal(LicenseCheck.Valid, LicenseFile.Check(text, Seller).Outcome);
        using var otherSeller = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.Equal(LicenseCheck.WrongKey, LicenseFile.Check(text, otherSeller).Outcome);
        Assert.Equal(LicenseCheck.NotALicense, LicenseFile.Check("not a license", Seller).Outcome);
        Assert.Equal(LicenseCheck.NotALicense, LicenseFile.Check(text[..(text.Length / 2)], Seller).Outcome);
        Assert.Equal(LicenseCheck.NotALicense, LicenseFile.Check("", Seller).Outcome);
    }

    [Fact]
    public void ALicense_StillReads_AfterAnEditorOrACopyChangedItsWhitespace()
    {
        var text = LicenseFile.Sign(For(ThisPc), Seller);
        // A byte-order mark and Windows line ends (Notepad), the text wrapped at 64 columns (an email),
        // NULs from UTF-16 read as UTF-8, and a stray word or quotes around it from a chat.
        var wrapped = string.Join("\r\n", Enumerable.Range(0, (text.Length + 63) / 64).Select(i => text.Substring(i * 64, Math.Min(64, text.Length - i * 64))));
        foreach (var variant in new[]
        {
            "\uFEFF" + text + "\r\n",
            wrapped,
            string.Concat(text.Select(c => c + "\0")),
            "license: \"" + text + "\"",
            "  \t" + text.Replace(",", ", ") + "\n\n",
        })
            Assert.Equal("محل الأمل", LicenseFile.Verify(variant, Seller)?.Customer);
        Assert.Equal(text, LicenseFile.Clean("\uFEFF" + wrapped + "\r\n"));
    }

    [Fact]
    public void TheToolAndTheApp_ShareOnePublicKey_AndAnyOtherKeyIsTold()
    {
        using var key = LicenseFile.ImportPem(PmsLicenseKey.PublicPem);
        Assert.Equal(ECCurve.NamedCurves.nistP256.Oid.Value, key.ExportParameters(false).Curve.Oid.Value);
        using var newPair = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.False(PmsLicenseKey.Matches(newPair));
    }
}
