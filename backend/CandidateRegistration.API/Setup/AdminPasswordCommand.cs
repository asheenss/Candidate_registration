using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CandidateRegistration.API.Configuration;
using CandidateRegistration.API.Services;
using Microsoft.Extensions.Configuration.UserSecrets;

namespace CandidateRegistration.API.Setup;

/// <summary>
/// "dotnet run -- set-admin-password": asks for a password and saves its hash in this computer's user secrets,
/// which live outside the project folder.
/// </summary>
internal static class AdminPasswordCommand
{
    public const string Name = "set-admin-password";
    private const int MinimumLength = 12;

    public static int Run()
    {
        var password = Prompt($"New administrator password (at least {MinimumLength} characters): ");
        if (password.Length < MinimumLength)
        {
            Console.Error.WriteLine($"The password must be at least {MinimumLength} characters long. Nothing was changed.");
            return 1;
        }

        if (Prompt("Repeat the password: ") != password)
        {
            Console.Error.WriteLine("The passwords do not match. Nothing was changed.");
            return 1;
        }

        var hash = AuthService.HashPassword(password);
        SaveToUserSecrets($"{AdminOptions.Section}:{nameof(AdminOptions.PasswordHash)}", hash);

        Console.WriteLine("Saved for local development. Restart the API if it is running.");
        Console.WriteLine($"On a server, set this environment variable instead: Admin__PasswordHash={hash}");
        return 0;
    }

    private static void SaveToUserSecrets(string key, string value)
    {
        var id = typeof(AdminPasswordCommand).Assembly
            .GetCustomAttributes(typeof(UserSecretsIdAttribute), false).Cast<UserSecretsIdAttribute>().Single().UserSecretsId;
        var path = PathHelper.GetSecretsPathFromSecretsId(id);

        var secrets = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path))!.AsObject() : [];
        secrets[key] = value;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, secrets.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string Prompt(string message)
    {
        Console.Write(message);
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? string.Empty;
        }

        var input = new StringBuilder();
        while (Console.ReadKey(intercept: true) is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                input.Length = Math.Max(0, input.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                input.Append(key.KeyChar);
            }
        }

        Console.WriteLine();
        return input.ToString();
    }
}
