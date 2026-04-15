using System.Text.Json;

public sealed class ConfigLoaderThemeTests
{
    [Fact]
    public void LoadOrCreate_InvalidTheme_FallsBackToDark()
    {
        using var temp = new TempConfigFile();
        var json = """
        {
          "ThemeMode": "neon",
          "DefaultProfile": "DBMVMT",
          "Profiles": [
            {
              "Name": "DBMVMT"
            }
          ]
        }
        """;
        File.WriteAllText(temp.Path, json);

        var loaded = ConfigLoader.LoadOrCreate(temp.Path);

        Assert.Equal("dark", loaded.ThemeMode);
    }

    [Fact]
    public void LoadOrCreate_LightTheme_IsPreserved()
    {
        using var temp = new TempConfigFile();
        var json = """
        {
          "ThemeMode": "LiGhT",
          "DefaultProfile": "DBMVMT",
          "Profiles": [
            {
              "Name": "DBMVMT"
            }
          ]
        }
        """;
        File.WriteAllText(temp.Path, json);

        var loaded = ConfigLoader.LoadOrCreate(temp.Path);

        Assert.Equal("light", loaded.ThemeMode);
    }

    [Fact]
    public void SaveAndReload_PersistsThemeMode()
    {
        using var temp = new TempConfigFile();

        var config = new AppConfig
        {
            ThemeMode = "light",
            DefaultProfile = "DBMVMT",
            Profiles =
            [
                new MovementProfile
                {
                    Name = "DBMVMT"
                }
            ]
        };

        ConfigLoader.Save(temp.Path, config);
        var loaded = ConfigLoader.LoadOrCreate(temp.Path);

        Assert.Equal("light", loaded.ThemeMode);

        var parsed = JsonDocument.Parse(File.ReadAllText(temp.Path));
        Assert.Equal("light", parsed.RootElement.GetProperty("ThemeMode").GetString());
    }

    private sealed class TempConfigFile : IDisposable
    {
        private readonly string _directory;
        public string Path { get; }

        public TempConfigFile()
        {
            _directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dbmvmt-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            Path = System.IO.Path.Combine(_directory, "appsettings.json");
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_directory))
                {
                    Directory.Delete(_directory, recursive: true);
                }
            }
            catch
            {
                // Ignore cleanup errors in tests.
            }
        }
    }
}