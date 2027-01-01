using Microsoft.AspNetCore.DataProtection;
using PMS.Admin.Application.Common.Interfaces;

namespace PMS.Admin.Api.Services;

/// <summary>
/// ASP.NET Data Protection, keys in <c>AdminSecurity:KeysPath</c> (default App_Data/keys, outside
/// the database): a copy of the database alone can't make two-factor codes. Losing the keys means
/// setting up two-factor again (<c>platform-admin reset-2fa</c>).
/// </summary>
public sealed class AdminSecretProtector : IAdminSecretProtector
{
    private const string Purpose = "PMS.Admin.TotpSecret";

    private readonly IDataProtector _protector;

    public AdminSecretProtector(IDataProtectionProvider provider) => _protector = provider.CreateProtector(Purpose);

    public string Protect(string plain) => _protector.Protect(plain);

    public string Unprotect(string protectedValue) => _protector.Unprotect(protectedValue);
}
