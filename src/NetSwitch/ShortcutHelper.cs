using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace NetSwitch
{
    /// <summary>
    /// Manages Windows Startup registration (HKCU Run) and .lnk shortcuts via WScript.Shell.
    /// </summary>
    internal static class ShortcutHelper
    {
        public const string DesktopToggleShortcutName = "NetSwitch Toggle.lnk";
        public const string StartupShortcutName = "NetSwitch.lnk";
        public const string StartupValueName = "NetSwitch";

        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupApprovedRunKeyPath =
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        public static string GetDesktopToggleShortcutPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                DesktopToggleShortcutName);
        }

        public static string GetStartupShortcutPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                StartupShortcutName);
        }

        public static bool IsStartupEnabled()
        {
            bool hasRunEntry = false;
            using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
            {
                if (runKey != null)
                {
                    object val = runKey.GetValue(StartupValueName);
                    hasRunEntry = val is string && !string.IsNullOrWhiteSpace((string)val);
                }
            }

            if (hasRunEntry)
            {
                using (RegistryKey approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunKeyPath, false))
                {
                    if (approvedKey != null)
                    {
                        byte[] data = approvedKey.GetValue(StartupValueName) as byte[];
                        if (!IsStartupApprovedBytesEnabled(data))
                        {
                            return false;
                        }
                    }
                }
                return true;
            }

            return File.Exists(GetStartupShortcutPath());
        }

        internal static bool IsStartupApprovedBytesEnabled(byte[] data)
        {
            if (data == null || data.Length == 0)
            {
                return true;
            }

            // Windows Task Manager / Settings sets byte[0] to an odd value (e.g. 0x03) when disabled,
            // and an even value (e.g. 0x02 or 0x06) when enabled.
            return (data[0] & 0x01) == 0;
        }

        public static void SetStartupEnabled(bool enabled)
        {
            // Remove any legacy Startup-folder shortcut to prevent duplicates.
            string legacyShortcut = GetStartupShortcutPath();
            if (File.Exists(legacyShortcut))
            {
                File.Delete(legacyShortcut);
            }

            if (!enabled)
            {
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (runKey != null && runKey.GetValue(StartupValueName) != null)
                    {
                        runKey.DeleteValue(StartupValueName, false);
                    }
                }
                return;
            }

            string exePath = ElevationHelper.GetCurrentExecutablePath();
            if (string.IsNullOrWhiteSpace(exePath))
            {
                throw new InvalidOperationException("مسیر فایل اجرایی یافت نشد.");
            }

            using (RegistryKey runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (runKey == null)
                {
                    throw new InvalidOperationException("دسترسی به کلید Startup در رجیستری ممکن نیست.");
                }
                runKey.SetValue(StartupValueName, "\"" + exePath + "\"", RegistryValueKind.String);
            }

            // Ensure Task Manager / Windows Settings Startup toggle is marked Enabled (0x02).
            using (RegistryKey approvedKey = Registry.CurrentUser.CreateSubKey(StartupApprovedRunKeyPath))
            {
                if (approvedKey != null)
                {
                    byte[] enabledBytes = new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
                    approvedKey.SetValue(StartupValueName, enabledBytes, RegistryValueKind.Binary);
                }
            }
        }

        public static void CreateDesktopToggleShortcut()
        {
            string exePath = ElevationHelper.GetCurrentExecutablePath();
            if (string.IsNullOrWhiteSpace(exePath))
            {
                throw new InvalidOperationException("مسیر فایل اجرایی یافت نشد.");
            }

            CreateShortcut(
                GetDesktopToggleShortcutPath(),
                exePath,
                "--toggle",
                Path.GetDirectoryName(exePath) ?? AppDomain.CurrentDomain.BaseDirectory,
                "تغییر سریع بین اینترنت وای‌فای و اینترنت سیمی (NetSwitch)",
                ResolveIconPath(exePath));
        }

        public static void CreateShortcut(
            string lnkPath,
            string targetPath,
            string arguments,
            string workingDirectory,
            string description,
            string iconPath = null)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
            {
                throw new InvalidOperationException("WScript.Shell در دسترس نیست.");
            }

            string parent = Path.GetDirectoryName(lnkPath);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            dynamic shell = Activator.CreateInstance(shellType);
            if (shell == null)
            {
                throw new InvalidOperationException("ایجاد نمونه WScript.Shell ناموفق بود.");
            }

            try
            {
                dynamic shortcut = shell.CreateShortcut(lnkPath);
                shortcut.TargetPath = targetPath;
                shortcut.Arguments = arguments;
                shortcut.WorkingDirectory = workingDirectory;
                shortcut.Description = description;
                if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
                {
                    shortcut.IconLocation = iconPath + ",0";
                }
                shortcut.Save();
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }

        private static string ResolveIconPath(string exePath)
        {
            string besideExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "NetSwitch.ico");
            if (File.Exists(besideExe))
            {
                return besideExe;
            }

            return exePath;
        }
    }
}
