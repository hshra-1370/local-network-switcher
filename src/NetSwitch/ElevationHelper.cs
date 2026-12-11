using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Security.Principal;

namespace NetSwitch
{
    internal enum ElevationStatus
    {
        Succeeded,
        CancelledByUser,
        Failed
    }

    internal sealed class ElevationResult
    {
        public ElevationStatus Status { get; private set; }
        public int ExitCode { get; private set; }
        public string ErrorMessage { get; private set; }

        public ElevationResult(ElevationStatus status, int exitCode = 0, string errorMessage = null)
        {
            Status = status;
            ExitCode = exitCode;
            ErrorMessage = errorMessage;
        }
    }

    /// <summary>
    /// Handles Windows Administrator checks and UAC self-elevation.
    /// </summary>
    internal static class ElevationHelper
    {
        public static string GetCurrentExecutablePath()
        {
            Assembly entry = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
            return entry.Location;
        }

        public static bool IsRunAsAdministrator()
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        /// <summary>
        /// Re-launches the current executable elevated with UAC confirmation and waits for completion.
        /// </summary>
        public static ElevationResult RunSelfElevated(IEnumerable<string> arguments)
        {
            string exePath = GetCurrentExecutablePath();
            if (string.IsNullOrWhiteSpace(exePath))
            {
                return new ElevationResult(ElevationStatus.Failed, -1, "مسیر فایل اجرایی یافت نشد.");
            }

            string joinedArgs = string.Join(" ", arguments.Select(QuoteArg));
            using (var process = new Process())
            {
                process.StartInfo = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = joinedArgs,
                    UseShellExecute = true,
                    Verb = "runas",
                    WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
                };

                try
                {
                    if (!process.Start())
                    {
                        return new ElevationResult(ElevationStatus.Failed, -1, "اجرای فرآیند با دسترسی مدیر ناموفق بود.");
                    }

                    process.WaitForExit();
                    return new ElevationResult(ElevationStatus.Succeeded, process.ExitCode);
                }
                catch (Win32Exception ex)
                {
                    if (ex.NativeErrorCode == 1223)
                    {
                        // ERROR_CANCELLED: user clicked "No" on the UAC prompt.
                        return new ElevationResult(ElevationStatus.CancelledByUser, 1223);
                    }

                    return new ElevationResult(ElevationStatus.Failed, -1, ex.Message);
                }
                catch (Exception ex)
                {
                    return new ElevationResult(ElevationStatus.Failed, -1, ex.Message);
                }
            }
        }

        private static string QuoteArg(string arg)
        {
            if (arg.Contains(" ") || arg.Contains("\""))
            {
                return "\"" + arg.Replace("\"", "\\\"") + "\"";
            }

            return arg;
        }
    }
}
