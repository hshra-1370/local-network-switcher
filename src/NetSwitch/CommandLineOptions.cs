using System;

namespace NetSwitch
{
    internal enum AppCommand
    {
        Tray,
        Toggle,
        WifiOnly,
        EthernetOnly,
        Status,
        EnableStartup,
        DisableStartup,
        Help
    }

    /// <summary>
    /// Parsed command-line options for NetSwitch.
    /// </summary>
    internal sealed class CommandLineOptions
    {
        public AppCommand Command { get; private set; }
        public bool FromTray { get; private set; }
        public string UnknownArgument { get; private set; }

        public CommandLineOptions(AppCommand command, bool fromTray, string unknownArgument = null)
        {
            Command = command;
            FromTray = fromTray;
            UnknownArgument = unknownArgument;
        }

        public static CommandLineOptions Parse(string[] args)
        {
            AppCommand command = AppCommand.Tray;
            bool fromTray = false;
            string unknown = null;

            if (args != null)
            {
                foreach (string raw in args)
                {
                    if (string.IsNullOrWhiteSpace(raw))
                    {
                        continue;
                    }

                    string arg = raw.Trim();
                    switch (arg.ToLowerInvariant())
                    {
                        case "--toggle":
                        case "-t":
                            command = AppCommand.Toggle;
                            break;
                        case "--wifi":
                        case "-w":
                            command = AppCommand.WifiOnly;
                            break;
                        case "--ethernet":
                        case "--wired":
                        case "-e":
                            command = AppCommand.EthernetOnly;
                            break;
                        case "--status":
                        case "-s":
                            command = AppCommand.Status;
                            break;
                        case "--enable-startup":
                            command = AppCommand.EnableStartup;
                            break;
                        case "--disable-startup":
                            command = AppCommand.DisableStartup;
                            break;
                        case "--from-tray":
                            fromTray = true;
                            break;
                        case "--help":
                        case "-h":
                        case "/?":
                            command = AppCommand.Help;
                            break;
                        default:
                            if (unknown == null)
                            {
                                unknown = arg;
                            }
                            break;
                    }
                }
            }

            return new CommandLineOptions(command, fromTray, unknown);
        }
    }
}
