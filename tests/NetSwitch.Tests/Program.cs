using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using NetSwitch;

namespace NetSwitch.Tests
{
    internal static class TestRunner
    {
        private static int Main()
        {
            var tests = new List<Tuple<string, Action>>
            {
                Tuple.Create<string, Action>("NetshParser parses real Windows table including spaces", TestNetshParser),
                Tuple.Create<string, Action>("NetshParser handles empty or header-only input", TestNetshParserEmpty),
                Tuple.Create<string, Action>("NetworkSnapshot classifies all active modes correctly", TestSnapshotModes),
                Tuple.Create<string, Action>("DetermineTarget handles Toggle across all adapter states", TestDetermineTargetToggle),
                Tuple.Create<string, Action>("DetermineTarget honors explicit WifiOnly and EthernetOnly", TestDetermineTargetExplicit),
                Tuple.Create<string, Action>("Switch enables target first then disables other", TestSwitchOrderSuccess),
                Tuple.Create<string, Action>("Switch does NOT disable active adapter if enable fails", TestSwitchSafetyWhenEnableFails),
                Tuple.Create<string, Action>("Switch fails safely when target adapter is missing", TestSwitchMissingAdapter),
                Tuple.Create<string, Action>("CommandLineOptions parses flags and unknown args", TestCommandLineOptions),
                Tuple.Create<string, Action>("AppConfig loads, creates defaults, and normalizes bounds", TestAppConfig),
                Tuple.Create<string, Action>("IconFactory builds disposable icons for every mode", TestIconFactory),
                Tuple.Create<string, Action>("StartupApproved binary flag detection works accurately", TestStartupApprovedBytes)
            };

            int passed = 0;
            int failed = 0;

            foreach (Tuple<string, Action> item in tests)
            {
                try
                {
                    item.Item2();
                    Console.WriteLine("[PASS] " + item.Item1);
                    passed++;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("[FAIL] " + item.Item1 + ": " + ex.Message);
                    failed++;
                }
            }

            Console.WriteLine(string.Format("Summary: {0} passed, {1} failed.", passed, failed));
            return failed == 0 ? 0 : 1;
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new InvalidOperationException(string.Format(
                    "{0}. Expected '{1}', got '{2}'.", message, expected, actual));
            }
        }

        private static void TestNetshParser()
        {
            const string sample =
                "\r\n" +
                "Admin State    State          Type             Interface Name\r\n" +
                "-------------------------------------------------------------------------\r\n" +
                "Enabled        Disconnected   Dedicated        Ethernet 4\r\n" +
                "Disabled       Disconnected   Dedicated        Local Area Connection 2\r\n" +
                "Disabled       Disconnected   Dedicated        Ethernet\r\n" +
                "Enabled        Connected      Dedicated        Wi-Fi\r\n";

            IReadOnlyList<NetshInterfaceEntry> entries = NetshParser.ParseInterfaceTable(sample);
            AssertEqual(4, entries.Count, "Parsed entry count");
            AssertEqual("Ethernet 4", entries[0].Name, "First adapter name");
            AssertTrue(entries[0].IsAdminEnabled, "Ethernet 4 admin enabled");
            AssertTrue(!entries[0].IsConnected, "Ethernet 4 disconnected");

            AssertEqual("Local Area Connection 2", entries[1].Name, "Multi-word adapter name");
            AssertTrue(!entries[1].IsAdminEnabled, "Local Area Connection 2 disabled");

            AssertEqual("Ethernet", entries[2].Name, "Physical Ethernet name");
            AssertTrue(!entries[2].IsAdminEnabled, "Ethernet disabled");

            AssertEqual("Wi-Fi", entries[3].Name, "Wi-Fi name");
            AssertTrue(entries[3].IsAdminEnabled, "Wi-Fi enabled");
            AssertTrue(entries[3].IsConnected, "Wi-Fi connected");
        }

        private static void TestNetshParserEmpty()
        {
            AssertEqual(0, NetshParser.ParseInterfaceTable("").Count, "Empty string");
            AssertEqual(0, NetshParser.ParseInterfaceTable("Admin State\n---").Count, "Header only");
        }

        private static void TestSnapshotModes()
        {
            var config = new AppConfig();

            NetworkSnapshot wifiOnly = CreateManager(true, true, false, false).GetSnapshot(config);
            AssertEqual(ActiveNetworkMode.WifiOnly, wifiOnly.ActiveMode, "WifiOnly mode");

            NetworkSnapshot ethOnly = CreateManager(false, false, true, true).GetSnapshot(config);
            AssertEqual(ActiveNetworkMode.EthernetOnly, ethOnly.ActiveMode, "EthernetOnly mode");

            NetworkSnapshot bothEnabled = CreateManager(true, false, true, true).GetSnapshot(config);
            AssertEqual(ActiveNetworkMode.BothEnabled, bothEnabled.ActiveMode, "BothEnabled mode");

            NetworkSnapshot bothDisabled = CreateManager(false, false, false, false).GetSnapshot(config);
            AssertEqual(ActiveNetworkMode.BothDisabled, bothDisabled.ActiveMode, "BothDisabled mode");
        }

        private static void TestDetermineTargetToggle()
        {
            var wifiOnly = new NetworkSnapshot(
                new AdapterState("Wi-Fi", true, true, true, "Connected"),
                new AdapterState("Ethernet", true, false, false, "Disconnected"));
            AssertEqual(SwitchTarget.Ethernet, NetworkManager.DetermineTarget(wifiOnly, AppCommand.Toggle), "WifiOnly -> Ethernet");

            var ethOnly = new NetworkSnapshot(
                new AdapterState("Wi-Fi", true, false, false, "Disconnected"),
                new AdapterState("Ethernet", true, true, false, "Disconnected"));
            AssertEqual(SwitchTarget.Wifi, NetworkManager.DetermineTarget(ethOnly, AppCommand.Toggle), "EthernetOnly -> Wifi");

            var bothEthConn = new NetworkSnapshot(
                new AdapterState("Wi-Fi", true, true, false, "Disconnected"),
                new AdapterState("Ethernet", true, true, true, "Connected"));
            AssertEqual(SwitchTarget.Wifi, NetworkManager.DetermineTarget(bothEthConn, AppCommand.Toggle), "BothEnabled (Eth connected) -> Wifi");

            var bothWifiConn = new NetworkSnapshot(
                new AdapterState("Wi-Fi", true, true, true, "Connected"),
                new AdapterState("Ethernet", true, true, false, "Disconnected"));
            AssertEqual(SwitchTarget.Ethernet, NetworkManager.DetermineTarget(bothWifiConn, AppCommand.Toggle), "BothEnabled (Wifi connected) -> Ethernet");

            var bothDisabled = new NetworkSnapshot(
                new AdapterState("Wi-Fi", true, false, false, "Disconnected"),
                new AdapterState("Ethernet", true, false, false, "Disconnected"));
            AssertEqual(SwitchTarget.Wifi, NetworkManager.DetermineTarget(bothDisabled, AppCommand.Toggle), "BothDisabled -> Wifi");
        }

        private static void TestDetermineTargetExplicit()
        {
            var wifiOnly = new NetworkSnapshot(
                new AdapterState("Wi-Fi", true, true, true, "Connected"),
                new AdapterState("Ethernet", true, false, false, "Disconnected"));

            AssertEqual(SwitchTarget.Wifi, NetworkManager.DetermineTarget(wifiOnly, AppCommand.WifiOnly), "Explicit WifiOnly");
            AssertEqual(SwitchTarget.Ethernet, NetworkManager.DetermineTarget(wifiOnly, AppCommand.EthernetOnly), "Explicit EthernetOnly");
        }

        private static void TestSwitchOrderSuccess()
        {
            const string table =
                "Admin State    State          Type             Interface Name\r\n" +
                "-------------------------------------------------------------------------\r\n" +
                "Disabled       Disconnected   Dedicated        Ethernet\r\n" +
                "Enabled        Connected      Dedicated        Wi-Fi\r\n";

            var fakeRunner = new FakeNetshRunner(table);
            var fakeRuntime = new FakeRuntimeProvider(new Dictionary<string, OperationalStatus>
            {
                { "Wi-Fi", OperationalStatus.Up }
            });

            var manager = new NetworkManager(fakeRunner, fakeRuntime);
            SwitchOutcome outcome = manager.Switch(new AppConfig(), AppCommand.Toggle);

            AssertTrue(outcome.Success, "Switch succeeded");
            AssertEqual((SwitchTarget?)SwitchTarget.Ethernet, outcome.Target, "Switched to Ethernet");
            AssertEqual(2, fakeRunner.SetCommands.Count, "Two set commands executed");
            AssertEqual("interface set interface name=\"Ethernet\" admin=enable", fakeRunner.SetCommands[0], "Enable Ethernet runs first");
            AssertEqual("interface set interface name=\"Wi-Fi\" admin=disable", fakeRunner.SetCommands[1], "Disable Wi-Fi runs second");
        }

        private static void TestSwitchSafetyWhenEnableFails()
        {
            const string table =
                "Admin State    State          Type             Interface Name\r\n" +
                "-------------------------------------------------------------------------\r\n" +
                "Disabled       Disconnected   Dedicated        Ethernet\r\n" +
                "Enabled        Connected      Dedicated        Wi-Fi\r\n";

            var fakeRunner = new FakeNetshRunner(table, true);
            var fakeRuntime = new FakeRuntimeProvider(new Dictionary<string, OperationalStatus>
            {
                { "Wi-Fi", OperationalStatus.Up }
            });

            var manager = new NetworkManager(fakeRunner, fakeRuntime);
            SwitchOutcome outcome = manager.Switch(new AppConfig(), AppCommand.Toggle);

            AssertTrue(!outcome.Success, "Switch reported failure");
            AssertEqual(1, fakeRunner.SetCommands.Count, "Only enable was attempted; disable was NOT called");
            AssertEqual("interface set interface name=\"Ethernet\" admin=enable", fakeRunner.SetCommands[0], "Attempted enable only");
        }

        private static void TestSwitchMissingAdapter()
        {
            const string table =
                "Admin State    State          Type             Interface Name\r\n" +
                "-------------------------------------------------------------------------\r\n" +
                "Enabled        Connected      Dedicated        Wi-Fi\r\n";

            var fakeRunner = new FakeNetshRunner(table);
            var fakeRuntime = new FakeRuntimeProvider(new Dictionary<string, OperationalStatus>
            {
                { "Wi-Fi", OperationalStatus.Up }
            });

            var manager = new NetworkManager(fakeRunner, fakeRuntime);
            SwitchOutcome outcome = manager.Switch(new AppConfig(), AppCommand.EthernetOnly);

            AssertTrue(!outcome.Success, "Missing adapter fails safely");
            AssertEqual(0, fakeRunner.SetCommands.Count, "No netsh set commands executed when target missing");
        }

        private static void TestCommandLineOptions()
        {
            AssertEqual(AppCommand.Tray, CommandLineOptions.Parse(new string[0]).Command, "Empty -> Tray");

            CommandLineOptions toggleFromTray = CommandLineOptions.Parse(new[] { "--toggle", "--from-tray" });
            AssertEqual(AppCommand.Toggle, toggleFromTray.Command, "--toggle parsed");
            AssertTrue(toggleFromTray.FromTray, "--from-tray parsed");

            AssertEqual(AppCommand.WifiOnly, CommandLineOptions.Parse(new[] { "-w" }).Command, "-w parsed");
            AssertEqual(AppCommand.EthernetOnly, CommandLineOptions.Parse(new[] { "--wired" }).Command, "--wired parsed");
            AssertEqual(AppCommand.Status, CommandLineOptions.Parse(new[] { "--status" }).Command, "--status parsed");
            AssertEqual(AppCommand.EnableStartup, CommandLineOptions.Parse(new[] { "--enable-startup" }).Command, "--enable-startup parsed");
            AssertEqual(AppCommand.DisableStartup, CommandLineOptions.Parse(new[] { "--disable-startup" }).Command, "--disable-startup parsed");
            AssertEqual(AppCommand.Help, CommandLineOptions.Parse(new[] { "/?" }).Command, "/? parsed");

            CommandLineOptions unknown = CommandLineOptions.Parse(new[] { "--bogus" });
            AssertEqual("--bogus", unknown.UnknownArgument, "Unknown argument captured");
        }

        private static void TestAppConfig()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "NetSwitchTests_" + Guid.NewGuid().ToString("N"));
            try
            {
                AppConfig created = AppConfig.Load(tempDir);
                AssertEqual("Wi-Fi", created.WifiAdapterName, "Default Wi-Fi name");
                AssertEqual("Ethernet", created.EthernetAdapterName, "Default Ethernet name");
                AssertTrue(File.Exists(Path.Combine(tempDir, "config.json")), "Default config.json written");

                File.WriteAllText(
                    Path.Combine(tempDir, "config.json"),
                    "{\"WifiAdapterName\":\"  Wi-Fi 2 \",\"EthernetAdapterName\":\"\",\"ToastDurationMs\":50000,\"ShowNotifications\":false}");

                AppConfig reloaded = AppConfig.Load(tempDir);
                AssertEqual("Wi-Fi 2", reloaded.WifiAdapterName, "Trimmed custom Wi-Fi");
                AssertEqual("Ethernet", reloaded.EthernetAdapterName, "Blank Ethernet restored to default");
                AssertEqual(10000, reloaded.ToastDurationMs, "Duration clamped to max 10000");
                AssertTrue(!reloaded.ShowNotifications, "ShowNotifications preserved");

                File.WriteAllText(Path.Combine(tempDir, "config.json"), "{broken json");
                AppConfig corruptFallback = AppConfig.Load(tempDir);
                AssertEqual("Wi-Fi", corruptFallback.WifiAdapterName, "Corrupt JSON falls back safely");
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
        }

        private static void TestIconFactory()
        {
            foreach (ActiveNetworkMode mode in Enum.GetValues(typeof(ActiveNetworkMode)))
            {
                using (Icon icon = IconFactory.CreateTrayIcon(mode))
                {
                    AssertTrue(icon.Width > 0 && icon.Height > 0, "Icon valid for " + mode);
                }
            }
        }

        private static void TestStartupApprovedBytes()
        {
            AssertTrue(ShortcutHelper.IsStartupApprovedBytesEnabled(null), "Null defaults enabled");
            AssertTrue(ShortcutHelper.IsStartupApprovedBytesEnabled(new byte[0]), "Empty defaults enabled");
            AssertTrue(ShortcutHelper.IsStartupApprovedBytesEnabled(new byte[] { 2, 0, 0, 0 }), "0x02 is enabled");
            AssertTrue(ShortcutHelper.IsStartupApprovedBytesEnabled(new byte[] { 6, 0, 0, 0 }), "0x06 is enabled");
            AssertTrue(!ShortcutHelper.IsStartupApprovedBytesEnabled(new byte[] { 3, 0, 0, 0 }), "0x03 is disabled");
            AssertTrue(!ShortcutHelper.IsStartupApprovedBytesEnabled(new byte[] { 7, 0, 0, 0 }), "0x07 is disabled");
        }

        private static NetworkManager CreateManager(bool wifiEnabled, bool wifiConnected, bool ethEnabled, bool ethConnected)
        {
            string wifiAdmin = wifiEnabled ? "Enabled" : "Disabled";
            string wifiConn = wifiConnected ? "Connected" : "Disconnected";
            string ethAdmin = ethEnabled ? "Enabled" : "Disabled";
            string ethConn = ethConnected ? "Connected" : "Disconnected";

            string table = string.Format(
                "Admin State    State          Type             Interface Name\r\n" +
                "-------------------------------------------------------------------------\r\n" +
                "{0,-14} {1,-14} Dedicated        Ethernet\r\n" +
                "{2,-14} {3,-14} Dedicated        Wi-Fi\r\n",
                ethAdmin, ethConn, wifiAdmin, wifiConn);

            var statuses = new Dictionary<string, OperationalStatus>();
            if (wifiEnabled)
            {
                statuses["Wi-Fi"] = wifiConnected ? OperationalStatus.Up : OperationalStatus.Down;
            }
            if (ethEnabled)
            {
                statuses["Ethernet"] = ethConnected ? OperationalStatus.Up : OperationalStatus.Down;
            }

            return new NetworkManager(new FakeNetshRunner(table), new FakeRuntimeProvider(statuses));
        }

        private sealed class FakeNetshRunner : INetshRunner
        {
            private readonly string _tableOutput;
            private readonly bool _failOnEnable;

            public List<string> SetCommands { get; private set; }

            public FakeNetshRunner(string tableOutput, bool failOnEnable = false)
            {
                _tableOutput = tableOutput;
                _failOnEnable = failOnEnable;
                SetCommands = new List<string>();
            }

            public CommandExecutionResult Run(string arguments)
            {
                if (arguments.StartsWith("interface show", StringComparison.OrdinalIgnoreCase))
                {
                    return new CommandExecutionResult(0, _tableOutput, string.Empty);
                }

                SetCommands.Add(arguments);
                if (_failOnEnable && arguments.IndexOf("admin=enable", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return new CommandExecutionResult(1, string.Empty, "Access is denied.");
                }

                return new CommandExecutionResult(0, "Ok.", string.Empty);
            }
        }

        private sealed class FakeRuntimeProvider : IRuntimeInterfaceProvider
        {
            private readonly IReadOnlyDictionary<string, OperationalStatus> _statuses;

            public FakeRuntimeProvider(IReadOnlyDictionary<string, OperationalStatus> statuses)
            {
                _statuses = statuses;
            }

            public IReadOnlyDictionary<string, OperationalStatus> GetActiveOperationalStatuses()
            {
                return _statuses;
            }
        }
    }
}
