using System.Diagnostics;
using Microsoft.Win32;

namespace IslaDinamica.Services;

public static class UninstallLauncher
{
    private const string AppId = "IslaDinamica.Desktop";

    public static bool TryLaunch()
    {
        var command = FindUninstallCommand();
        if (string.IsNullOrWhiteSpace(command))
        {
            return false;
        }

        try
        {
            var (fileName, arguments) = SplitCommand(command);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return false;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string? FindUninstallCommand()
    {
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            var roots = new[]
            {
                $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{AppId}_is1",
                $@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{AppId}_is1"
            };

            foreach (var root in roots)
            {
                using var key = hive.OpenSubKey(root);
                var uninstall = key?.GetValue("UninstallString") as string;
                if (!string.IsNullOrWhiteSpace(uninstall))
                {
                    return uninstall;
                }
            }
        }

        return null;
    }

    public static (string FileName, string Arguments) SplitCommand(string command)
    {
        var trimmed = command.Trim();
        if (trimmed.StartsWith('"'))
        {
            var end = trimmed.IndexOf('"', 1);
            if (end > 1)
            {
                var fileName = trimmed[1..end];
                var args = end + 1 < trimmed.Length ? trimmed[(end + 1)..].Trim() : string.Empty;
                return (fileName, args);
            }
        }

        var parts = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => (string.Empty, string.Empty),
            1 => (parts[0], string.Empty),
            _ => (parts[0], parts[1])
        };
    }
}
