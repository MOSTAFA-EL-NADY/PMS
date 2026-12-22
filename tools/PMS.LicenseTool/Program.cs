using System.Globalization;
using System.Security.Cryptography;
using PMS.SharedKernel.Licensing;

// The seller's license tool for the PMS desktop edition. Runs on the seller's own PC only: it holds
// the private key, which never goes into the repository or to a customer.
//
//   pms-license keygen --out <folder> --new-key-pair yes   (only to change keys; see below)
//   pms-license issue  --key <private.pem> --code <PMS1-…> --customer "<shop>" [--expires yyyy-MM-dd] --out <file.lic>
//   pms-license verify [--public <public.pem>] --license <file.lic> [--code <PMS1-…>]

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

          pms-license keygen --out <folder> --new-key-pair yes   (only to change keys; see below)
              Makes a new key pair: private key (keep it safe, never share it) and public key
              (paste it into EmbeddedLicensePublicKey.Pem and rebuild the app).

          pms-license issue --key <private.pem> --code <activation code> --customer "<shop name>" [--expires yyyy-MM-dd] --out <file.lic>
              Makes a license for the PC whose activation code the shop sent (Settings → License).

          pms-license verify [--public <public.pem>] --license <file.lic> [--code <activation code>]   (default key: the one built into PMS)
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
    // A new pair is almost never what's wanted: every installed PMS trusts only the key compiled
    // into it (PmsLicenseKey.PublicPem), so licenses from a new pair are refused until PMS is
    // rebuilt with it and reinstalled on every shop's PC. Ask for that in so many words.
    if (!options.ContainsKey("new-key-pair"))
    {
        Console.Error.WriteLine("keygen makes a NEW key pair. PMS refuses licenses from it until its public key replaces");
        Console.Error.WriteLine("PmsLicenseKey.PublicPem and PMS is rebuilt and reinstalled on every PC.");
        Console.Error.WriteLine("To make licenses, use 'issue' with the PMS private key you already have.");
        Console.Error.WriteLine("If you really mean to change keys: keygen --out <folder> --new-key-pair yes");
        return 2;
    }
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
    Console.WriteLine("A NEW key pair: PMS refuses its licenses until this public key replaces PmsLicenseKey.PublicPem");
    Console.WriteLine("(src/Backend/PMS.SharedKernel/Licensing/LicenseFile.cs) and PMS is rebuilt and reinstalled.");
    Console.WriteLine("Already have PMS's key? Keep using it and delete these files.");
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
    // A license signed with another key is refused by every installed PMS ("made with another key"):
    // most often a key pair made with keygen after PMS was built. Say so now, not at the shop.
    if (!PmsLicenseKey.Matches(key))
    {
        Console.Error.WriteLine("This private key is not the one PMS was built with, so PMS would refuse its licenses.");
        Console.Error.WriteLine("Use the private key whose public key is in PmsLicenseKey.PublicPem (src/Backend/PMS.SharedKernel/Licensing/LicenseFile.cs).");
        return 4;
    }
    var payload = new LicensePayload
    {
        LicenseId = LicenseFile.NewLicenseId(),
        Customer = Require(options, "customer"),
        Machine = code!.ComponentHashes,
        IssuedAt = DateTime.UtcNow,
        ExpiresAt = expires,
    };
    var output = Require(options, "out");
    var text = LicenseFile.Sign(payload, key);
    // Plain ASCII, no byte-order mark: the same bytes on every PC and editor.
    File.WriteAllText(output, text, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    using (var embedded = LicenseFile.ImportPem(PmsLicenseKey.PublicPem))
    {
        if (LicenseFile.Check(File.ReadAllText(output), embedded).Outcome != LicenseCheck.Valid)
        {
            Console.Error.WriteLine($"{output} was written but doesn't read back as a valid license.");
            return 5;
        }
    }
    Console.WriteLine($"License {payload.LicenseId} for \"{payload.Customer}\" written to {output}" +
        (expires is null ? " (never expires)." : $" (expires {expires:yyyy-MM-dd})."));
    return 0;
}

static int Verify(Dictionary<string, string> options)
{
    // Without --public: the key compiled into PMS, which is what the app checks with.
    using var key = LicenseFile.ImportPem(options.TryGetValue("public", out var publicPath) ? File.ReadAllText(publicPath) : PmsLicenseKey.PublicPem);
    var check = LicenseFile.Check(File.ReadAllText(Require(options, "license")), key);
    if (check.Payload is not { } payload)
    {
        Console.Error.WriteLine(check.Outcome == LicenseCheck.WrongKey
            ? "Not signed with this key (another key made it, or it was changed after signing)."
            : "That file is not a PMS license (or it is cut short).");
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
