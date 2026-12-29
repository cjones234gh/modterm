using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Windows.Foundation;

namespace modtermTE
{
    internal sealed class UserConfigurationStore
    {
        private const string DefaultThemeName = "Bluefang";

        public string UserConfigDirectory { get; }
        public string UserAppConfigPath { get; }

        public UserConfigurationStore()
        {
            UserConfigDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "modterm");
            Directory.CreateDirectory(UserConfigDirectory);
            UserAppConfigPath = Path.Combine(UserConfigDirectory, "userAppConfig.json");
            CopyDefaultThemeFiles(overwriteExisting: false);
        }

        public void Save(UserAppConfiguration configuration)
        {
            string json = JsonSerializer.Serialize(configuration, new JsonSerializerOptions { WriteIndented = true });
            modterm.ConfigurationFile.WriteAtomic(UserAppConfigPath, json);
        }

        public void SaveTheme(ThemeConfiguration themeConfiguration)
        {
            string themePath = Path.Combine(UserConfigDirectory, $"theme_{themeConfiguration.Name}.json");
            string themeJson = JsonSerializer.Serialize(themeConfiguration, new JsonSerializerOptions { WriteIndented = true });
            modterm.ConfigurationFile.WriteAtomic(themePath, themeJson);
        }

        public UserAppConfiguration LoadConfig()
        {
            string json = File.ReadAllText(UserAppConfigPath);
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new InvalidDataException("User configuration file is empty.");
            }

            var configuration = JsonSerializer.Deserialize<UserAppConfiguration>(json);
            if (configuration is null)
            {
                throw new InvalidDataException("User configuration deserialized to null.");
            }

            if (configuration.TerminalShell is null)
            {
                throw new InvalidDataException("Terminal shell is missing.");
            }

            if (configuration.ThemeConfiguration is null)
            {
                throw new InvalidDataException("Theme configuration is missing.");
            }

            if (configuration.ShellConfigurations is null)
            {
                throw new InvalidDataException("Shell configurations are missing.");
            }

            UserAppConfiguration.MigrateLegacyAnimationSettings(json, configuration);
            UserAppConfiguration.EnsureFontSizes(configuration);
            return configuration;
        }

        public UserAppConfiguration CreateDefault()
        {
            ThemeConfiguration theme;
            try
            {
                theme = LoadTheme(DefaultThemeName);
            }
            catch
            {
                theme = new ThemeConfiguration { Name = DefaultThemeName };
            }

            return new UserAppConfiguration
            {
                LastWindowLocation = new Point(100, 100),
                WindowSize = new Size(800, 600),
                TerminalFont = modterm.BundledFonts.BlexMonoNerdFontFamilyName,
                LabelFont = modterm.BundledFonts.BlexMonoNerdFontFamilyName,
                TerminalFontSize = 12.0f,
                TitleFontSize = 9.3f,
                TerminalShell = new Shell
                {
                    Name = "powershell",
                    Path = @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe",
                    Arguments = ""
                },
                TerminalCursor = modterm.TerminalCursorStyles.Solid,
                ThemeConfiguration = theme,
                ShellConfigurations = new List<Shell>
                {
                    new Shell { Name = "cmd", Path = @"C:\Windows\System32\cmd.exe", Arguments = "" },
                    new Shell { Name = "powershell", Path = @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", Arguments = "" },
                    new Shell { Name = "bash", Path = @"C:\Program Files\Git\bin\bash.exe", Arguments = "" },
                    new Shell { Name = "wsl", Path = "wsl.exe", Arguments = "" },
                }
            };
        }

        public IReadOnlyList<string> GetThemeNames()
        {
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string path in Directory.GetFiles(UserConfigDirectory, "theme_*.json"))
            {
                names.Add(Path.GetFileNameWithoutExtension(path).Substring(6));
            }

            string bundledThemesDirectory = GetBundledDefaultThemesDirectory();
            if (Directory.Exists(bundledThemesDirectory))
            {
                foreach (string path in Directory.GetFiles(bundledThemesDirectory, "theme_*.json"))
                {
                    names.Add(Path.GetFileNameWithoutExtension(path).Substring(6));
                }
            }

            return names.ToList();
        }

        public ThemeConfiguration LoadTheme(string themeName)
        {
            string fileName = $"theme_{themeName}.json";
            string userThemePath = Path.Combine(UserConfigDirectory, fileName);
            string themePath = File.Exists(userThemePath)
                ? userThemePath
                : Path.Combine(GetBundledDefaultThemesDirectory(), fileName);

            if (!File.Exists(themePath))
            {
                throw new FileNotFoundException($"Theme file not found: {fileName}", themePath);
            }

            var theme = JsonSerializer.Deserialize<ThemeConfiguration>(File.ReadAllText(themePath));
            if (theme is null)
            {
                throw new InvalidDataException($"Theme file deserialized to null: {fileName}");
            }

            theme.Name = themeName;
            return theme;
        }

        private static string GetBundledDefaultThemesDirectory()
            => Path.Combine(AppContext.BaseDirectory, "Assets", "DefaultThemes");

        private void CopyDefaultThemeFiles(bool overwriteExisting)
        {
            string sourceDirectory = GetBundledDefaultThemesDirectory();
            if (!Directory.Exists(sourceDirectory))
            {
                return;
            }

            foreach (string sourcePath in Directory.GetFiles(sourceDirectory, "theme_*.json"))
            {
                string destinationPath = Path.Combine(UserConfigDirectory, Path.GetFileName(sourcePath));
                if (!overwriteExisting && File.Exists(destinationPath))
                {
                    continue;
                }

                File.Copy(sourcePath, destinationPath, overwriteExisting);
            }
        }
    }
}
