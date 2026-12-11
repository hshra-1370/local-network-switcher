using System;
using System.IO;
using System.Web.Script.Serialization;

namespace NetSwitch
{
    /// <summary>
    /// Application configuration loaded from config.json alongside the executable.
    /// </summary>
    internal sealed class AppConfig
    {
        public string WifiAdapterName { get; set; }
        public string EthernetAdapterName { get; set; }
        public int ToastDurationMs { get; set; }
        public bool ShowNotifications { get; set; }

        public AppConfig()
        {
            WifiAdapterName = "Wi-Fi";
            EthernetAdapterName = "Ethernet";
            ToastDurationMs = 2600;
            ShowNotifications = true;
        }

        /// <summary>
        /// Loads configuration from disk or creates a default config.json when absent.
        /// </summary>
        public static AppConfig Load(string baseDirectory = null)
        {
            string dir = string.IsNullOrWhiteSpace(baseDirectory)
                ? AppDomain.CurrentDomain.BaseDirectory
                : baseDirectory;
            string path = Path.Combine(dir, "config.json");

            if (!File.Exists(path))
            {
                var defaults = new AppConfig();
                TrySave(path, defaults);
                return defaults;
            }

            try
            {
                string json = File.ReadAllText(path);
                var serializer = new JavaScriptSerializer();
                var loaded = serializer.Deserialize<AppConfig>(json);
                if (loaded == null)
                {
                    return new AppConfig();
                }

                return Normalize(loaded);
            }
            catch
            {
                return new AppConfig();
            }
        }

        internal static AppConfig Normalize(AppConfig config)
        {
            config.WifiAdapterName = string.IsNullOrWhiteSpace(config.WifiAdapterName)
                ? "Wi-Fi"
                : config.WifiAdapterName.Trim();

            config.EthernetAdapterName = string.IsNullOrWhiteSpace(config.EthernetAdapterName)
                ? "Ethernet"
                : config.EthernetAdapterName.Trim();

            if (config.ToastDurationMs < 800)
            {
                config.ToastDurationMs = 800;
            }
            else if (config.ToastDurationMs > 10000)
            {
                config.ToastDurationMs = 10000;
            }

            return config;
        }

        private static void TrySave(string path, AppConfig config)
        {
            try
            {
                string parent = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(parent))
                {
                    Directory.CreateDirectory(parent);
                }

                var serializer = new JavaScriptSerializer();
                string formatted = string.Format(
                    "{{\r\n  \"WifiAdapterName\": {0},\r\n  \"EthernetAdapterName\": {1},\r\n  \"ToastDurationMs\": {2},\r\n  \"ShowNotifications\": {3}\r\n}}\r\n",
                    serializer.Serialize(config.WifiAdapterName),
                    serializer.Serialize(config.EthernetAdapterName),
                    config.ToastDurationMs,
                    config.ShowNotifications ? "true" : "false");

                File.WriteAllText(path, formatted);
            }
            catch
            {
                // Non-fatal if directory is read-only.
            }
        }
    }
}
