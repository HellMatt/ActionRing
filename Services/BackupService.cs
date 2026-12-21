using System;
using System.IO;
using System.IO.Compression;

namespace ActionRing.Services
{
    public static class BackupService
    {
        public static void ExportToZip(string zipPath, ConfigService configService, PluginService pluginService, IconService iconService)
        {
            configService.Save();
            string baseDir = AppContext.BaseDirectory;
            string tempDir = Path.Combine(Path.GetTempPath(), "ActionRing_Export_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                if (File.Exists(configService.ConfigPath))
                    File.Copy(configService.ConfigPath, Path.Combine(tempDir, "config.json"), true);

                CopyDirectoryIfExists(pluginService.PluginsDirectory, Path.Combine(tempDir, "plugins"));
                CopyDirectoryIfExists(iconService.IconsDirectory, Path.Combine(tempDir, "icons"));

                if (File.Exists(zipPath))
                    File.Delete(zipPath);

                ZipFile.CreateFromDirectory(tempDir, zipPath, CompressionLevel.Optimal, false);
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        public static void ImportFromZip(string zipPath, ConfigService configService, PluginService pluginService, IconService iconService)
        {
            if (!File.Exists(zipPath))
                throw new FileNotFoundException("Archive ZIP introuvable.", zipPath);

            string tempDir = Path.Combine(Path.GetTempPath(), "ActionRing_Import_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                ZipFile.ExtractToDirectory(zipPath, tempDir, true);

                string cfgSrc = Path.Combine(tempDir, "config.json");
                if (File.Exists(cfgSrc))
                    File.Copy(cfgSrc, configService.ConfigPath, true);

                string pluginsSrc = Path.Combine(tempDir, "plugins");
                if (Directory.Exists(pluginsSrc))
                    CopyDirectoryIfExists(pluginsSrc, pluginService.PluginsDirectory);

                string iconsSrc = Path.Combine(tempDir, "icons");
                if (Directory.Exists(iconsSrc))
                    CopyDirectoryIfExists(iconsSrc, iconService.IconsDirectory);

                configService.Load();
                var plugins = pluginService.LoadAll();
                configService.SyncPluginProfiles(plugins);
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        private static void CopyDirectoryIfExists(string sourceDir, string targetDir)
        {
            if (!Directory.Exists(sourceDir)) return;
            Directory.CreateDirectory(targetDir);

            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string dest = Path.Combine(targetDir, Path.GetFileName(file));
                File.Copy(file, dest, true);
            }

            foreach (string subDir in Directory.GetDirectories(sourceDir))
            {
                string destSub = Path.Combine(targetDir, Path.GetFileName(subDir));
                CopyDirectoryIfExists(subDir, destSub);
            }
        }
    }
}