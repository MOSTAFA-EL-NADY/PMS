using OtpNet;
using PMS.Admin.Application.Common.Accounts;
using PMS.Admin.Application.Common.Interfaces;
using QRCoder;

namespace PMS.Admin.Api.Services;

/// <summary>TOTP with Otp.NET (RFC 6238, SHA-1, 6 digits, 30 s) and QR codes with QRCoder; both MIT-licensed.</summary>
public sealed class TotpService : ITotpService
{
    /// <summary>160 bits, the length RFC 4226 recommends for the shared secret.</summary>
    private const int SecretBytes = 20;
    /// <summary>Pixels per QR module: about 250 px for an otpauth address, sharp on a phone's camera.</summary>
    private const int QrPixelsPerModule = 6;

    private readonly TimeProvider _clock;

    public TotpService(TimeProvider clock) => _clock = clock;

    public string NewSecret() => Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(SecretBytes));

    public string SetupUri(string secret, string accountName)
        => new OtpUri(OtpType.Totp, secret, accountName, AdminAccountRules.TotpIssuer).ToString();

    public string QrCodeDataUri(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(QrPixelsPerModule);
        return "data:image/png;base64," + Convert.ToBase64String(png);
    }

    public long? Verify(string secret, string code, long? lastUsedStep)
    {
        var totp = new Totp(Base32Encoding.ToBytes(secret));
        var ok = totp.VerifyTotp(_clock.GetUtcNow().UtcDateTime, code, out var step, VerificationWindow.RfcSpecifiedNetworkDelay);
        return ok && (lastUsedStep is null || step > lastUsedStep) ? step : null;
    }
}
