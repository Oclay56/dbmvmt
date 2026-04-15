public sealed class ConfigLoaderNormalizationTests
{
    [Fact]
    public void LoadOrCreate_ClampsNewMovementAndDebounceFields()
    {
        using var temp = new TempConfigFile();
        var json = """
        {
          "InputBackend": "invalid-backend",
          "DefaultProfile": "DBMVMT",
          "Profiles": [
            {
              "Name": "DBMVMT",
              "TurnHysteresisDeg": 100.0,
              "LateralResponseMultiplier": 0.01,
              "ForwardResponseMultiplier": 10.0
            }
          ]
        }
        """;
        File.WriteAllText(temp.Path, json);

        var loaded = ConfigLoader.LoadOrCreate(temp.Path);
        var profile = loaded.Profiles[0];

        Assert.Equal("keyboard", loaded.InputBackend);
        Assert.Equal(45.0, profile.TurnHysteresisDeg);
        Assert.Equal(0.25, profile.LateralResponseMultiplier);
        Assert.Equal(4.0, profile.ForwardResponseMultiplier);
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
