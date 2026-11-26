using System.IO;
using System.Text.Json;

namespace IslaDinamica.Services;

public sealed class UpdateFeedOptions
{
    public string GitHubOwner { get; set; } = "TU_USUARIO";
    public string GitHubRepo { get; set; } = "IslaDinamica";

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "IslaDinamica",
        "update-feed.json");

    public static UpdateFeedOptions Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<UpdateFeedOptions>(json, JsonOptions);
                if (loaded is not null
                    && !string.IsNullOrWhiteSpace(loaded.GitHubOwner)
                    && !string.IsNullOrWhiteSpace(loaded.GitHubRepo))
                {
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall through to defaults / embedded file.
        }

        var embedded = Path.Combine(AppContext.BaseDirectory, "update-feed.json");
        try
        {
            if (File.Exists(embedded))
            {
                var json = File.ReadAllText(embedded);
                var loaded = JsonSerializer.Deserialize<UpdateFeedOptions>(json, JsonOptions);
                if (loaded is not null)
                {
                    return loaded;
                }
            }
        }
        catch
        {
            // Defaults below.
        }

        return new UpdateFeedOptions();
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
}
