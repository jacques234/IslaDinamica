using IslaDinamica.Services;

namespace IslaDinamica.Tests;

public class UninstallLauncherTests
{
    [Fact]
    public void FindUninstallCommand_does_not_throw_when_missing()
    {
        var command = UninstallLauncher.FindUninstallCommand();
        // May be null on developer machines without an installed build.
        Assert.True(command is null || command.Contains("unins", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\App\\unins000.exe\"", "C:\\Program Files\\App\\unins000.exe", "")]
    [InlineData("\"C:\\App\\unins000.exe\" /SILENT", "C:\\App\\unins000.exe", "/SILENT")]
    [InlineData("C:\\App\\unins000.exe", "C:\\App\\unins000.exe", "")]
    public void SplitCommand_parses_quoted_paths(string raw, string file, string args)
    {
        var (fileName, arguments) = UninstallLauncher.SplitCommand(raw);
        Assert.Equal(file, fileName);
        Assert.Equal(args, arguments);
    }
}
