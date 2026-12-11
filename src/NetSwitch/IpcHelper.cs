using System;
using System.IO;
using System.Threading;
using System.Web.Script.Serialization;

namespace NetSwitch
{
    internal sealed class SwitchNotificationPayload
    {
        public long TimestampUtcTicks { get; set; }
        public bool Success { get; set; }
        public string TargetName { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }

        public SwitchTarget? Target
        {
            get
            {
                SwitchTarget parsed;
                if (!string.IsNullOrEmpty(TargetName) && Enum.TryParse(TargetName, true, out parsed))
                {
                    return parsed;
                }
                return null;
            }
        }
    }

    /// <summary>
    /// Cross-elevation signaling between the elevated toggle run and the normal-privilege tray icon.
    /// </summary>
    internal static class IpcHelper
    {
        public const string TrayMutexName = @"Local\NetSwitch_Tray_SingleInstance_v1";
        public const string RefreshEventName = @"Local\NetSwitch_Tray_RefreshEvent_v1";

        private static string StateDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NetSwitch");
            }
        }

        private static string EventFilePath
        {
            get { return Path.Combine(StateDirectory, "last_event.json"); }
        }

        public static void WriteLastEvent(SwitchOutcome outcome)
        {
            try
            {
                Directory.CreateDirectory(StateDirectory);
                var payload = new SwitchNotificationPayload
                {
                    TimestampUtcTicks = DateTime.UtcNow.Ticks,
                    Success = outcome.Success,
                    TargetName = outcome.Target.HasValue ? outcome.Target.Value.ToString() : null,
                    Title = outcome.Title,
                    Message = outcome.Message
                };
                var serializer = new JavaScriptSerializer();
                File.WriteAllText(EventFilePath, serializer.Serialize(payload));
            }
            catch
            {
                // Non-fatal: tray will still refresh adapter status.
            }
        }

        public static SwitchNotificationPayload TryReadRecentEvent(TimeSpan maxAge)
        {
            try
            {
                if (!File.Exists(EventFilePath))
                {
                    return null;
                }

                string json = File.ReadAllText(EventFilePath);
                var serializer = new JavaScriptSerializer();
                var payload = serializer.Deserialize<SwitchNotificationPayload>(json);
                if (payload == null)
                {
                    return null;
                }

                var ts = new DateTime(payload.TimestampUtcTicks, DateTimeKind.Utc);
                if (DateTime.UtcNow - ts > maxAge)
                {
                    return null;
                }

                return payload;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Signals a running tray instance if present. Returns true if a tray instance received the signal.
        /// </summary>
        public static bool TrySignalTrayRefresh(SwitchOutcome outcome = null)
        {
            if (outcome != null)
            {
                WriteLastEvent(outcome);
            }

            try
            {
                using (EventWaitHandle refreshEvent = EventWaitHandle.OpenExisting(RefreshEventName))
                {
                    refreshEvent.Set();
                    return true;
                }
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                return false;
            }
            catch
            {
                return false;
            }
        }
    }
}
