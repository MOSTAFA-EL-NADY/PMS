using System.Text;
using PMS.Admin.Application.Provisioning;
using PMS.Application.Common.Exceptions;

namespace PMS.Admin.Api.Cli;

/// <summary>
/// <c>dotnet run --project src/Backend/PMS.Admin.Api -- platform-admin &lt;command&gt;</c>, on the server
/// itself, with the same settings as the API (the database and the two-factor keys):
/// <list type="bullet">
/// <item><c>create --email &lt;email&gt; --name &lt;name&gt;</c>: a new admin (two-factor is set up at the first sign-in)</item>
/// <item><c>reset-2fa --email &lt;email&gt;</c>: after a lost phone; two-factor is set up again at the next sign-in</item>
/// <item><c>reset-password --email &lt;email&gt;</c>: a forgotten password</item>
/// </list>
/// The password is typed at a hidden prompt (twice), or read from the first line of standard input
/// with <c>--password-stdin</c> (scripts, the e2e tests). It is never an argument, so it never lands
/// in the shell's history or the process list.
/// </summary>
public static class AdminCli
{
    public const string CommandName = "platform-admin";

    public static bool IsCommand(string[] args) => args.Length > 0 && args[0] == CommandName;

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        var command = args.Length > 1 ? args[1] : string.Empty;
        var email = Option(args, "--email");
        try
        {
            using var scope = services.CreateScope();
            var provisioning = scope.ServiceProvider.GetRequiredService<IPlatformAdminProvisioning>();
            switch (command)
            {
                case "create" when email is not null && Option(args, "--name") is { } name:
                    await provisioning.CreateAsync(email, name, ReadPassword(args), CancellationToken.None);
                    Console.WriteLine("Platform admin created. Sign in to the admin app to set up two-factor sign-in.");
                    return 0;
                case "reset-2fa" when email is not null:
                    await provisioning.ResetTotpAsync(email, CancellationToken.None);
                    Console.WriteLine("Two-factor sign-in cleared. It is set up again at the next sign-in; every session ended.");
                    return 0;
                case "reset-password" when email is not null:
                    await provisioning.ResetPasswordAsync(email, ReadPassword(args), CancellationToken.None);
                    Console.WriteLine("Password changed; every session ended.");
                    return 0;
                default:
                    Console.Error.WriteLine(Usage);
                    return 2;
            }
        }
        catch (AppException ex)
        {
            Console.Error.WriteLine($"{ex.Code}: {ex.Message}");
            return 1;
        }
        catch (Exception ex) when (ex is Npgsql.NpgsqlException or Microsoft.EntityFrameworkCore.DbUpdateException)
        {
            // The database isn't there or isn't migrated yet: the shops API migrates it when it starts.
            Console.Error.WriteLine($"The database can't be used: {ex.Message} (check ConnectionStrings:Postgres, and start the shops API once so it applies its migrations).");
            return 1;
        }
    }

    private const string Usage = """
        Usage:
          platform-admin create --email <email> --name <name> [--password-stdin]
          platform-admin reset-2fa --email <email>
          platform-admin reset-password --email <email> [--password-stdin]
        """;

    private static string? Option(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static string ReadPassword(string[] args)
    {
        if (args.Contains("--password-stdin"))
            return Console.In.ReadLine() ?? string.Empty;

        var first = Prompt("Password: ");
        var second = Prompt("Repeat the password: ");
        if (first != second)
            throw new BusinessRuleException(PMS.SharedKernel.Common.ErrorCodes.Validation.Equal, "The two passwords are not the same.");
        return first;
    }

    /// <summary>Reads a line without showing it.</summary>
    private static string Prompt(string label)
    {
        Console.Write(label);
        var text = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace) { if (text.Length > 0) text.Length--; continue; }
            text.Append(key.KeyChar);
        }
        Console.WriteLine();
        return text.ToString();
    }
}
