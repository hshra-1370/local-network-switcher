using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace NetSwitch
{
    internal static class Program
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int dwProcessId);

        private const int ATTACH_PARENT_PROCESS = -1;

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            CommandLineOptions options = CommandLineOptions.Parse(args);
            AppConfig config = AppConfig.Load();

            if (!string.IsNullOrWhiteSpace(options.UnknownArgument))
            {
                AttachConsoleIfAvailable();
                Console.Error.WriteLine("Unknown argument: " + options.UnknownArgument);
                PrintUsage();
                return 2;
            }

            switch (options.Command)
            {
                case AppCommand.Help:
                    return HandleHelp();
                case AppCommand.Status:
                    return HandleStatus(config);
                case AppCommand.EnableStartup:
                    ShortcutHelper.SetStartupEnabled(true);
                    AttachConsoleIfAvailable();
                    Console.WriteLine("Startup enabled.");
                    return 0;
                case AppCommand.DisableStartup:
                    ShortcutHelper.SetStartupEnabled(false);
                    AttachConsoleIfAvailable();
                    Console.WriteLine("Startup disabled.");
                    return 0;
                case AppCommand.Toggle:
                case AppCommand.WifiOnly:
                case AppCommand.EthernetOnly:
                    return HandleSwitchCommand(config, options);
                default:
                    return HandleTray(config);
            }
        }

        private static int HandleHelp()
        {
            AttachConsoleIfAvailable();
            PrintUsage();
            return 0;
        }

        private static int HandleStatus(AppConfig config)
        {
            AttachConsoleIfAvailable();
            var manager = new NetworkManager();
            NetworkSnapshot snapshot = manager.GetSnapshot(config);
            Console.WriteLine("Mode: " + snapshot.ActiveMode);
            Console.WriteLine(string.Format(
                "Wi-Fi ({0}): Exists={1}, Enabled={2}, Connected={3}",
                snapshot.Wifi.Name,
                snapshot.Wifi.Exists,
                snapshot.Wifi.IsAdminEnabled,
                snapshot.Wifi.IsConnected));
            Console.WriteLine(string.Format(
                "Ethernet ({0}): Exists={1}, Enabled={2}, Connected={3}",
                snapshot.Ethernet.Name,
                snapshot.Ethernet.Exists,
                snapshot.Ethernet.IsAdminEnabled,
                snapshot.Ethernet.IsConnected));
            return 0;
        }

        private static int HandleSwitchCommand(AppConfig config, CommandLineOptions options)
        {
            if (!ElevationHelper.IsRunAsAdministrator())
            {
                var forwardArgs = new List<string>();
                if (options.Command == AppCommand.WifiOnly)
                {
                    forwardArgs.Add("--wifi");
                }
                else if (options.Command == AppCommand.EthernetOnly)
                {
                    forwardArgs.Add("--ethernet");
                }
                else
                {
                    forwardArgs.Add("--toggle");
                }

                if (options.FromTray)
                {
                    forwardArgs.Add("--from-tray");
                }

                ElevationResult elevation = ElevationHelper.RunSelfElevated(forwardArgs);
                if (elevation.Status == ElevationStatus.CancelledByUser)
                {
                    if (!options.FromTray && config.ShowNotifications)
                    {
                        ToastForm.ShowBlocking(
                            "تغییر شبکه لغو شد",
                            "پنجره تایید دسترسی (UAC) لغو گردید.",
                            ToastKind.Info,
                            config.ToastDurationMs);
                    }
                    return 0;
                }

                if (elevation.Status == ElevationStatus.Failed)
                {
                    if (!options.FromTray && config.ShowNotifications)
                    {
                        ToastForm.ShowBlocking(
                            "خطا در اجرای دسترسی مدیر",
                            elevation.ErrorMessage ?? "خطای نامشخص",
                            ToastKind.Error,
                            config.ToastDurationMs);
                    }
                    return 1;
                }

                return elevation.ExitCode;
            }

            var manager = new NetworkManager();
            SwitchOutcome outcome = manager.Switch(config, options.Command);
            IpcHelper.WriteLastEvent(outcome);

            if (!options.FromTray)
            {
                bool signaledRunningTray = IpcHelper.TrySignalTrayRefresh(outcome);
                if (!signaledRunningTray && config.ShowNotifications)
                {
                    ToastForm.ShowBlocking(
                        outcome.Title,
                        outcome.Message,
                        ToastForm.KindFromOutcome(outcome.Success, outcome.Target),
                        config.ToastDurationMs);
                }
            }

            return outcome.Success ? 0 : 1;
        }

        private static int HandleTray(AppConfig config)
        {
            bool createdNew;
            using (var singleInstanceMutex = new Mutex(true, IpcHelper.TrayMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    if (config.ShowNotifications)
                    {
                        var manager = new NetworkManager();
                        NetworkSnapshot snapshot = manager.GetSnapshot(config);
                        string desc;
                        if (snapshot.ActiveMode == ActiveNetworkMode.WifiOnly)
                        {
                            desc = "این برنامه هم‌اکنون در نوار وظیفه فعال است (وضعیت: وای‌فای).";
                        }
                        else if (snapshot.ActiveMode == ActiveNetworkMode.EthernetOnly)
                        {
                            desc = "این برنامه هم‌اکنون در نوار وظیفه فعال است (وضعیت: سیمی).";
                        }
                        else
                        {
                            desc = "این برنامه هم‌اکنون کنار ساعت ویندوز فعال است.";
                        }
                        ToastForm.ShowBlocking("NetSwitch فعال است", desc, ToastKind.Info, config.ToastDurationMs);
                    }
                    return 0;
                }

                using (var context = new TrayApplicationContext(config))
                {
                    Application.Run(context);
                }
                GC.KeepAlive(singleInstanceMutex);
                return 0;
            }
        }

        private static void AttachConsoleIfAvailable()
        {
            AttachConsole(ATTACH_PARENT_PROCESS);
        }

        private static void PrintUsage()
        {
            Console.WriteLine("NetSwitch - Wi-Fi / Wired Ethernet Switcher");
            Console.WriteLine("  (no args)    Start system tray monitor");
            Console.WriteLine("  --toggle     Toggle between Wi-Fi and Ethernet (triggers UAC)");
            Console.WriteLine("  --wifi       Enable Wi-Fi and disable Ethernet (triggers UAC)");
            Console.WriteLine("  --ethernet   Enable Ethernet and disable Wi-Fi (triggers UAC)");
            Console.WriteLine("  --status           Print current adapter status");
            Console.WriteLine("  --enable-startup   Register NetSwitch in Windows Startup");
            Console.WriteLine("  --disable-startup  Remove NetSwitch from Windows Startup");
            Console.WriteLine("  --help             Show this help");
        }
    }
}
