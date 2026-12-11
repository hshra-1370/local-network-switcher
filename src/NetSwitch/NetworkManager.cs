using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;

namespace NetSwitch
{
    internal enum ActiveNetworkMode
    {
        WifiOnly,
        EthernetOnly,
        BothEnabled,
        BothDisabled,
        MissingAdapter
    }

    internal enum SwitchTarget
    {
        Wifi,
        Ethernet
    }

    internal sealed class NetshInterfaceEntry
    {
        public string Name { get; private set; }
        public string AdminState { get; private set; }
        public string ConnectState { get; private set; }
        public string Type { get; private set; }

        public NetshInterfaceEntry(string name, string adminState, string connectState, string type)
        {
            Name = name;
            AdminState = adminState;
            ConnectState = connectState;
            Type = type;
        }

        public bool IsAdminEnabled
        {
            get { return string.Equals(AdminState, "Enabled", StringComparison.OrdinalIgnoreCase); }
        }

        public bool IsConnected
        {
            get { return string.Equals(ConnectState, "Connected", StringComparison.OrdinalIgnoreCase); }
        }
    }

    internal sealed class AdapterState
    {
        public string Name { get; private set; }
        public bool Exists { get; private set; }
        public bool IsAdminEnabled { get; private set; }
        public bool IsConnected { get; private set; }
        public string RawConnectState { get; private set; }

        public AdapterState(string name, bool exists, bool isAdminEnabled, bool isConnected, string rawConnectState)
        {
            Name = name;
            Exists = exists;
            IsAdminEnabled = isAdminEnabled;
            IsConnected = isConnected;
            RawConnectState = rawConnectState;
        }
    }

    internal sealed class NetworkSnapshot
    {
        public AdapterState Wifi { get; private set; }
        public AdapterState Ethernet { get; private set; }

        public NetworkSnapshot(AdapterState wifi, AdapterState ethernet)
        {
            Wifi = wifi;
            Ethernet = ethernet;
        }

        public ActiveNetworkMode ActiveMode
        {
            get
            {
                if (!Wifi.Exists || !Ethernet.Exists)
                {
                    return ActiveNetworkMode.MissingAdapter;
                }

                if (Wifi.IsAdminEnabled && !Ethernet.IsAdminEnabled)
                {
                    return ActiveNetworkMode.WifiOnly;
                }

                if (!Wifi.IsAdminEnabled && Ethernet.IsAdminEnabled)
                {
                    return ActiveNetworkMode.EthernetOnly;
                }

                if (Wifi.IsAdminEnabled && Ethernet.IsAdminEnabled)
                {
                    return ActiveNetworkMode.BothEnabled;
                }

                return ActiveNetworkMode.BothDisabled;
            }
        }
    }

    internal sealed class CommandExecutionResult
    {
        public int ExitCode { get; private set; }
        public string StandardOutput { get; private set; }
        public string StandardError { get; private set; }

        public CommandExecutionResult(int exitCode, string standardOutput, string standardError)
        {
            ExitCode = exitCode;
            StandardOutput = standardOutput;
            StandardError = standardError;
        }
    }

    internal sealed class SwitchOutcome
    {
        public bool Success { get; private set; }
        public SwitchTarget? Target { get; private set; }
        public string Title { get; private set; }
        public string Message { get; private set; }
        public NetworkSnapshot Snapshot { get; private set; }

        public SwitchOutcome(
            bool success,
            SwitchTarget? target,
            string title,
            string message,
            NetworkSnapshot snapshot = null)
        {
            Success = success;
            Target = target;
            Title = title;
            Message = message;
            Snapshot = snapshot;
        }
    }

    internal sealed class FastNetworkSignature : IEquatable<FastNetworkSignature>
    {
        public bool WifiEnabled { get; private set; }
        public bool WifiConnected { get; private set; }
        public bool EthernetEnabled { get; private set; }
        public bool EthernetConnected { get; private set; }

        public FastNetworkSignature(bool wifiEnabled, bool wifiConnected, bool ethernetEnabled, bool ethernetConnected)
        {
            WifiEnabled = wifiEnabled;
            WifiConnected = wifiConnected;
            EthernetEnabled = ethernetEnabled;
            EthernetConnected = ethernetConnected;
        }

        public bool Equals(FastNetworkSignature other)
        {
            if (other == null)
            {
                return false;
            }

            return WifiEnabled == other.WifiEnabled
                && WifiConnected == other.WifiConnected
                && EthernetEnabled == other.EthernetEnabled
                && EthernetConnected == other.EthernetConnected;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as FastNetworkSignature);
        }

        public override int GetHashCode()
        {
            int hash = 17;
            hash = hash * 31 + (WifiEnabled ? 1 : 0);
            hash = hash * 31 + (WifiConnected ? 1 : 0);
            hash = hash * 31 + (EthernetEnabled ? 1 : 0);
            hash = hash * 31 + (EthernetConnected ? 1 : 0);
            return hash;
        }
    }

    internal interface INetshRunner
    {
        CommandExecutionResult Run(string arguments);
    }

    internal interface IRuntimeInterfaceProvider
    {
        IReadOnlyDictionary<string, OperationalStatus> GetActiveOperationalStatuses();
    }

    internal sealed class ProcessNetshRunner : INetshRunner
    {
        public CommandExecutionResult Run(string arguments)
        {
            using (var process = new Process())
            {
                process.StartInfo = new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                process.Start();
                string stdout = process.StandardOutput.ReadToEnd();
                string stderr = process.StandardError.ReadToEnd();
                process.WaitForExit(15000);

                return new CommandExecutionResult(process.ExitCode, stdout, stderr);
            }
        }
    }

    internal sealed class SystemRuntimeInterfaceProvider : IRuntimeInterfaceProvider
    {
        public IReadOnlyDictionary<string, OperationalStatus> GetActiveOperationalStatuses()
        {
            var map = new Dictionary<string, OperationalStatus>(StringComparer.OrdinalIgnoreCase);
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                map[ni.Name] = ni.OperationalStatus;
            }
            return map;
        }
    }

    internal static class NetshParser
    {
        private static readonly Regex TableRowRegex = new Regex(
            @"^\s*(\S+)\s+(\S+)\s+(\S+)\s+(.+?)\s*$",
            RegexOptions.Compiled);

        /// <summary>
        /// Parses the output of `netsh interface show interface`.
        /// </summary>
        public static IReadOnlyList<NetshInterfaceEntry> ParseInterfaceTable(string output)
        {
            var results = new List<NetshInterfaceEntry>();
            if (string.IsNullOrWhiteSpace(output))
            {
                return results;
            }

            bool seenSeparator = false;
            using (var reader = new StringReader(output))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed))
                    {
                        continue;
                    }

                    if (!seenSeparator)
                    {
                        if (trimmed.StartsWith("---", StringComparison.Ordinal))
                        {
                            seenSeparator = true;
                        }
                        continue;
                    }

                    Match match = TableRowRegex.Match(line);
                    if (!match.Success)
                    {
                        continue;
                    }

                    results.Add(new NetshInterfaceEntry(
                        match.Groups[4].Value.Trim(),
                        match.Groups[1].Value.Trim(),
                        match.Groups[2].Value.Trim(),
                        match.Groups[3].Value.Trim()));
                }
            }

            return results;
        }
    }

    /// <summary>
    /// Reads Windows network adapter state and executes safe Wi-Fi / Ethernet switching.
    /// </summary>
    internal sealed class NetworkManager
    {
        private readonly INetshRunner _netsh;
        private readonly IRuntimeInterfaceProvider _runtimeProvider;

        public NetworkManager()
            : this(new ProcessNetshRunner(), new SystemRuntimeInterfaceProvider())
        {
        }

        public NetworkManager(INetshRunner netsh, IRuntimeInterfaceProvider runtimeProvider)
        {
            _netsh = netsh;
            _runtimeProvider = runtimeProvider;
        }

        /// <summary>
        /// Reads fast in-process operational state without spawning netsh.
        /// Disabled adapters are absent from NetworkInterface.GetAllNetworkInterfaces().
        /// </summary>
        public FastNetworkSignature GetFastSignature(AppConfig config)
        {
            IReadOnlyDictionary<string, OperationalStatus> statuses = _runtimeProvider.GetActiveOperationalStatuses();
            OperationalStatus wifiStatus;
            OperationalStatus ethStatus;
            bool wifiEnabled = statuses.TryGetValue(config.WifiAdapterName, out wifiStatus);
            bool ethEnabled = statuses.TryGetValue(config.EthernetAdapterName, out ethStatus);
            return new FastNetworkSignature(
                wifiEnabled,
                wifiEnabled && wifiStatus == OperationalStatus.Up,
                ethEnabled,
                ethEnabled && ethStatus == OperationalStatus.Up);
        }

        /// <summary>
        /// Queries authoritative adapter state via netsh and runtime NetworkInterface statuses.
        /// </summary>
        public NetworkSnapshot GetSnapshot(AppConfig config)
        {
            CommandExecutionResult result = _netsh.Run("interface show interface");
            IReadOnlyList<NetshInterfaceEntry> entries = NetshParser.ParseInterfaceTable(result.StandardOutput);
            IReadOnlyDictionary<string, OperationalStatus> runtimeStatuses =
                _runtimeProvider.GetActiveOperationalStatuses();

            AdapterState wifi = ResolveAdapter(config.WifiAdapterName, entries, runtimeStatuses);
            AdapterState ethernet = ResolveAdapter(config.EthernetAdapterName, entries, runtimeStatuses);
            return new NetworkSnapshot(wifi, ethernet);
        }

        private static AdapterState ResolveAdapter(
            string adapterName,
            IReadOnlyList<NetshInterfaceEntry> entries,
            IReadOnlyDictionary<string, OperationalStatus> runtimeStatuses)
        {
            NetshInterfaceEntry entry = entries.FirstOrDefault(
                e => string.Equals(e.Name, adapterName, StringComparison.OrdinalIgnoreCase));

            OperationalStatus runtimeStatus;
            bool hasRuntime = runtimeStatuses.TryGetValue(adapterName, out runtimeStatus);

            if (entry == null && !hasRuntime)
            {
                return new AdapterState(adapterName, false, false, false, "Missing");
            }

            bool isEnabled = hasRuntime || (entry != null && entry.IsAdminEnabled);
            bool isConnected = (hasRuntime && runtimeStatus == OperationalStatus.Up)
                || (entry != null && entry.IsConnected);
            string rawState = entry != null
                ? entry.ConnectState
                : (isConnected ? "Connected" : "Disconnected");

            return new AdapterState(adapterName, true, isEnabled, isConnected, rawState);
        }

        /// <summary>
        /// Determines which adapter should be enabled when toggling or applying an explicit command.
        /// </summary>
        public static SwitchTarget DetermineTarget(NetworkSnapshot snapshot, AppCommand command)
        {
            if (command == AppCommand.WifiOnly)
            {
                return SwitchTarget.Wifi;
            }

            if (command == AppCommand.EthernetOnly)
            {
                return SwitchTarget.Ethernet;
            }

            return DetermineToggleTarget(snapshot);
        }

        private static SwitchTarget DetermineToggleTarget(NetworkSnapshot snapshot)
        {
            if (snapshot.Wifi.IsAdminEnabled && !snapshot.Ethernet.IsAdminEnabled)
            {
                return SwitchTarget.Ethernet;
            }

            if (!snapshot.Wifi.IsAdminEnabled && snapshot.Ethernet.IsAdminEnabled)
            {
                return SwitchTarget.Wifi;
            }

            if (snapshot.Wifi.IsAdminEnabled && snapshot.Ethernet.IsAdminEnabled)
            {
                // When both are enabled, switch away from the currently connected link.
                if (snapshot.Ethernet.IsConnected)
                {
                    return SwitchTarget.Wifi;
                }

                return SwitchTarget.Ethernet;
            }

            // Both disabled: restore Wi-Fi by default.
            return SwitchTarget.Wifi;
        }

        /// <summary>
        /// Applies the requested switch by enabling the target adapter first, then disabling the other.
        /// </summary>
        public SwitchOutcome Switch(AppConfig config, AppCommand command)
        {
            NetworkSnapshot before = GetSnapshot(config);
            SwitchTarget target = DetermineTarget(before, command);

            AdapterState enableAdapter = target == SwitchTarget.Wifi ? before.Wifi : before.Ethernet;
            AdapterState disableAdapter = target == SwitchTarget.Wifi ? before.Ethernet : before.Wifi;

            if (!enableAdapter.Exists)
            {
                return new SwitchOutcome(
                    false,
                    target,
                    "خطا در تغییر شبکه",
                    string.Format("آداپتور «{0}» روی سیستم پیدا نشد.", enableAdapter.Name),
                    before);
            }

            if (!enableAdapter.IsAdminEnabled)
            {
                CommandExecutionResult enableResult = SetAdapterAdminState(enableAdapter.Name, true);
                if (enableResult.ExitCode != 0)
                {
                    string detail = FirstNonEmpty(enableResult.StandardError, enableResult.StandardOutput);
                    return new SwitchOutcome(
                        false,
                        target,
                        "خطا در فعال‌سازی آداپتور",
                        string.Format("فعال کردن «{0}» ناموفق بود: {1}", enableAdapter.Name, detail),
                        GetSnapshot(config));
                }
            }

            if (disableAdapter.Exists && disableAdapter.IsAdminEnabled)
            {
                CommandExecutionResult disableResult = SetAdapterAdminState(disableAdapter.Name, false);
                if (disableResult.ExitCode != 0)
                {
                    string detail = FirstNonEmpty(disableResult.StandardError, disableResult.StandardOutput);
                    return new SwitchOutcome(
                        false,
                        target,
                        "خطا در غیرفعال‌سازی آداپتور",
                        string.Format("«{0}» فعال شد، اما غیرفعال کردن «{1}» ناموفق بود: {2}", enableAdapter.Name, disableAdapter.Name, detail),
                        GetSnapshot(config));
                }
            }

            NetworkSnapshot after = GetSnapshot(config);
            if (target == SwitchTarget.Ethernet)
            {
                return new SwitchOutcome(
                    true,
                    target,
                    "اینترنت سیمی فعال شد",
                    "آداپتور Ethernet روشن و Wi-Fi خاموش شد.",
                    after);
            }

            return new SwitchOutcome(
                true,
                target,
                "وای‌فای فعال شد",
                "آداپتور Wi-Fi روشن و Ethernet خاموش شد.",
                after);
        }

        private CommandExecutionResult SetAdapterAdminState(string adapterName, bool enable)
        {
            string safeName = adapterName.Replace("\"", string.Empty);
            string state = enable ? "enable" : "disable";
            return _netsh.Run(string.Format("interface set interface name=\"{0}\" admin={1}", safeName, state));
        }

        private static string FirstNonEmpty(string first, string second)
        {
            if (!string.IsNullOrWhiteSpace(first))
            {
                return first.Trim();
            }

            if (!string.IsNullOrWhiteSpace(second))
            {
                return second.Trim();
            }

            return "دسترسی یا خطای سیستمی";
        }
    }
}
