using System.Globalization;
using System.Security.Cryptography;
using PMS.SharedKernel.Licensing;

// The seller's license tool for the PMS desktop edition. Runs on the seller's own PC only: it holds
// the private key, which never goes into the repository or to a customer.
//
//   pms-license keygen --out <folder>
//   pms-license issue  --key <private.pem> --code <PMS1-…> --customer "<shop>" [--expires yyyy-MM-dd] --out <file.lic>
//   pms-license verify --public <public.pem> --license <file.lic> [--code <PMS1-…>]

return args.FirstOrDefault() switch
{
    "keygen" => KeyGen(Options(args)),
    "issue" => Issue(Options(args)),
    "verify" => Verify(Options(args)),
    _ => Usage(),
};

static int Usage()
{
    Console.WriteLine("""
        PMS desktop license tool

          pms-license keygen --out <folder>
              Makes a new key pair: private key (keep it safe, never share it) and public key
              (paste it into EmbeddedLicensePublicKey.Pem and rebuild the app).

          pms-license issue --key <private.pem> --code <activation code> --customer "<shop name>" [--expires yyyy-MM-dd] --out <file.lic>
              Makes a license for the PC whose activation code the shop sent (Settings → License).

          pms-license verify --public <public.pem> --license <file.lic> [--code <activation code>]
              Checks a license's signature (and that it fits a PC).
        """);
    return 1;
}

static Dictionary<string, string> Options(string[] args)
{
    var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 1; i < args.Length - 1; i++)
        if (args[i].StartsWith("--", StringComparison.Ordinal))
            options[args[i][2..]] = args[++i];
    return options;
}

static string Require(Dictionary<string, string> options, string name)
    => options.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
        ? value
        : throw new ArgumentException($"--{name} is required.");

static int KeyGen(Dictionary<string, string> options)
{
    var folder = Require(options, "out");
    Directory.CreateDirectory(folder);
    using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    var privatePath = Path.Combine(folder, "pms-license-private.pem");
    if (File.Exists(privatePath))
    {
        Console.Error.WriteLine($"{privatePath} exists already; refusing to replace a private key.");
        return 2;
    }
    File.WriteAllText(privatePath, key.ExportPkcs8PrivateKeyPem());
    File.WriteAllText(Path.Combine(folder, "pms-license-public.pem"), key.ExportSubjectPublicKeyInfoPem());
    Console.WriteLine("Public key (paste into src/Backend/PMS.Infrastructure/Desktop/LicenseService.cs, EmbeddedLicensePublicKey.Pem):");
    Console.WriteLine(key.ExportSubjectPublicKeyInfoPem());
    return 0;
}

static int Issue(Dictionary<string, string> options)
{
    if (!ActivationCode.TryParse(Require(options, "code"), out var code))
    {
        Console.Error.WriteLine("That activation code is mistyped (its check digits don't match).");
        return 2;
    }
    DateTime? expires = options.TryGetValue("expires", out var e)
        ? DateTime.SpecifyKind(DateTime.ParseExact(e, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1), DateTimeKind.Utc)
        : null;
    using var key = LicenseFile.ImportPem(File.ReadAllText(Require(options, "key")));
    var payload = new LicensePayload
    {
        LicenseId = LicenseFile.NewLicenseId(),
        Customer = Require(options, "customer"),
        Machine = code!.ComponentHashes,
        IssuedAt = DateTime.UtcNow,
        ExpiresAt = expires,
    };
    var output = Require(options, "out");
    File.WriteAllText(output, LicenseFile.Sign(payload, key));
    Console.WriteLine($"License {payload.LicenseId} for \"{payload.Customer}\" written to {output}" +
        (expires is null ? " (never expires)." : $" (expires {expires:yyyy-MM-dd})."));
    return 0;
}

static int Verify(Dictionary<string, string> options)
{
    using var key = LicenseFile.ImportPem(File.ReadAllText(Require(options, "public")));
    var payload = LicenseFile.Verify(File.ReadAllText(Require(options, "license")), key);
    if (payload is null)
    {
        Console.Error.WriteLine("Not a valid license for this key (wrong key, or changed after signing).");
        return 2;
    }
    Console.WriteLine($"Valid: {payload.LicenseId}, \"{payload.Customer}\", issued {payload.IssuedAt:yyyy-MM-dd}" +
        (payload.ExpiresAt is { } x ? $", expires {x:yyyy-MM-dd}" : ", never expires"));
    if (options.TryGetValue("code", out var c))
    {
        if (!ActivationCode.TryParse(c, out var code)) { Console.Error.WriteLine("Mistyped activation code."); return 2; }
        var fits = LicenseRules.FitsMachine(payload, code!);
        Console.WriteLine(fits ? "It fits that PC." : "It does NOT fit that PC.");
        return fits ? 0 : 3;
    }
    return 0;
}
