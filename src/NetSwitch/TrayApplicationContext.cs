using System;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NetSwitch
{
    /// <summary>
    /// Manages the persistent System Tray icon, RTL context menu, fast status monitoring, and IPC notifications.
    /// </summary>
    internal sealed class TrayApplicationContext : ApplicationContext
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        private sealed class UiMarshalerControl : Control
        {
            private readonly uint _taskbarCreatedMsg;
            private readonly Action _onTaskbarCreated;

            public UiMarshalerControl(Action onTaskbarCreated)
            {
                _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
                _onTaskbarCreated = onTaskbarCreated;
            }

            protected override void WndProc(ref Message m)
            {
                if (_taskbarCreatedMsg != 0 && m.Msg == (int)_taskbarCreatedMsg && _onTaskbarCreated != null)
                {
                    _onTaskbarCreated();
                }
                base.WndProc(ref m);
            }
        }

        private readonly AppConfig _config;
        private readonly NetworkManager _networkManager;
        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _statusHeaderItem;
        private readonly ToolStripMenuItem _toggleItem;
        private readonly ToolStripMenuItem _wifiOnlyItem;
        private readonly ToolStripMenuItem _ethernetOnlyItem;
        private readonly ToolStripMenuItem _startupItem;
        private readonly System.Windows.Forms.Timer _pollTimer;
        private System.Windows.Forms.Timer _taskbarWaitTimer;
        private int _taskbarWaitAttempts;
        private readonly UiMarshalerControl _uiMarshaler;
        private readonly EventWaitHandle _refreshEvent;
        private readonly RegisteredWaitHandle _refreshWaitHandle;

        private Icon _currentIcon;
        private ActiveNetworkMode? _lastMode;
        private FastNetworkSignature _lastSignature;
        private bool _isSwitching;
        private bool _disposed;

        public TrayApplicationContext(AppConfig config)
        {
            _config = config;
            _networkManager = new NetworkManager();

            // Hidden window handle guarantees safe UI-thread BeginInvoke and catches TaskbarCreated.
            _uiMarshaler = new UiMarshalerControl(ReattachTrayIcon);
            IntPtr unused = _uiMarshaler.Handle;

            _menu = new ContextMenuStrip
            {
                RightToLeft = RightToLeft.Yes,
                Font = new Font("Tahoma", 9f),
                ShowImageMargin = false
            };

            _statusHeaderItem = new ToolStripMenuItem("در حال بررسی وضعیت شبکه...")
            {
                Enabled = false
            };

            _toggleItem = new ToolStripMenuItem("تغییر وضعیت (Toggle)")
            {
                Font = new Font("Tahoma", 9f, FontStyle.Bold)
            };
            _toggleItem.Click += async delegate { await TriggerSwitchAsync(AppCommand.Toggle); };

            _wifiOnlyItem = new ToolStripMenuItem("فقط وای‌فای (Wi-Fi)");
            _wifiOnlyItem.Click += async delegate { await TriggerSwitchAsync(AppCommand.WifiOnly); };

            _ethernetOnlyItem = new ToolStripMenuItem("فقط اینترنت سیمی (Ethernet)");
            _ethernetOnlyItem.Click += async delegate { await TriggerSwitchAsync(AppCommand.EthernetOnly); };

            var refreshItem = new ToolStripMenuItem("بروزرسانی وضعیت");
            refreshItem.Click += delegate { RefreshStatusAndUi(true); };

            var desktopShortcutItem = new ToolStripMenuItem("ایجاد شورتکات روی دسکتاپ");
            desktopShortcutItem.Click += delegate { CreateDesktopShortcut(); };

            _startupItem = new ToolStripMenuItem("اجرای خودکار با ویندوز")
            {
                Checked = ShortcutHelper.IsStartupEnabled()
            };
            _startupItem.Click += delegate { ToggleStartup(); };

            var exitItem = new ToolStripMenuItem("خروج");
            exitItem.Click += delegate { ExitApplication(); };

            _menu.Items.AddRange(new ToolStripItem[]
            {
                _statusHeaderItem,
                new ToolStripSeparator(),
                _toggleItem,
                _wifiOnlyItem,
                _ethernetOnlyItem,
                new ToolStripSeparator(),
                refreshItem,
                desktopShortcutItem,
                _startupItem,
                new ToolStripSeparator(),
                exitItem
            });

            _menu.Opening += delegate
            {
                _startupItem.Checked = ShortcutHelper.IsStartupEnabled();
            };

            _notifyIcon = new NotifyIcon
            {
                ContextMenuStrip = _menu,
                Visible = false,
                Text = "NetSwitch"
            };
            _notifyIcon.MouseClick += async delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    await TriggerSwitchAsync(AppCommand.Toggle);
                }
            };

            _refreshEvent = new EventWaitHandle(false, EventResetMode.AutoReset, IpcHelper.RefreshEventName);
            _refreshWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                _refreshEvent,
                OnExternalRefreshSignal,
                null,
                Timeout.Infinite,
                false);

            NetworkChange.NetworkAvailabilityChanged += OnSystemNetworkChanged;
            NetworkChange.NetworkAddressChanged += OnSystemNetworkChanged;

            _pollTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            _pollTimer.Tick += delegate { RefreshStatusAndUi(false); };
            _pollTimer.Start();

            RefreshStatusAndUi(true);
            _notifyIcon.Visible = true;

            if (FindWindow("Shell_TrayWnd", null) == IntPtr.Zero)
            {
                StartTaskbarReadinessWait();
            }
        }

        private void StartTaskbarReadinessWait()
        {
            _taskbarWaitTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _taskbarWaitTimer.Tick += delegate
            {
                _taskbarWaitAttempts++;
                if (_disposed)
                {
                    StopTaskbarReadinessWait();
                    return;
                }

                if (FindWindow("Shell_TrayWnd", null) != IntPtr.Zero)
                {
                    ReattachTrayIcon();
                    StopTaskbarReadinessWait();
                }
                else if (_taskbarWaitAttempts >= 30)
                {
                    StopTaskbarReadinessWait();
                }
            };
            _taskbarWaitTimer.Start();
        }

        private void StopTaskbarReadinessWait()
        {
            if (_taskbarWaitTimer != null)
            {
                _taskbarWaitTimer.Stop();
                _taskbarWaitTimer.Dispose();
                _taskbarWaitTimer = null;
            }
        }

        private void ReattachTrayIcon()
        {
            if (_disposed || _notifyIcon.Icon == null)
            {
                return;
            }

            _notifyIcon.Visible = false;
            _notifyIcon.Visible = true;
        }

        private void OnSystemNetworkChanged(object sender, EventArgs e)
        {
            PostToUi(delegate { RefreshStatusAndUi(false); });
        }

        private void OnExternalRefreshSignal(object state, bool timedOut)
        {
            PostToUi(delegate
            {
                RefreshStatusAndUi(true);
                SwitchNotificationPayload evt = IpcHelper.TryReadRecentEvent(TimeSpan.FromSeconds(15));
                if (evt != null && _config.ShowNotifications)
                {
                    ToastForm.ShowNonBlocking(
                        evt.Title,
                        evt.Message,
                        ToastForm.KindFromOutcome(evt.Success, evt.Target),
                        _config.ToastDurationMs);
                }
            });
        }

        private void PostToUi(Action action)
        {
            if (_disposed || !_uiMarshaler.IsHandleCreated)
            {
                return;
            }

            try
            {
                _uiMarshaler.BeginInvoke(action);
            }
            catch
            {
                // Ignore during shutdown.
            }
        }

        private void RefreshStatusAndUi(bool forceNetsh)
        {
            if (_disposed)
            {
                return;
            }

            FastNetworkSignature currentSignature = _networkManager.GetFastSignature(_config);
            if (!forceNetsh && _lastSignature != null && _lastSignature.Equals(currentSignature))
            {
                return;
            }

            _lastSignature = currentSignature;
            NetworkSnapshot snapshot = _networkManager.GetSnapshot(_config);
            UpdateTrayVisuals(snapshot);
        }

        private void UpdateTrayVisuals(NetworkSnapshot snapshot)
        {
            ActiveNetworkMode mode = snapshot.ActiveMode;

            if (_lastMode != mode)
            {
                Icon newIcon = IconFactory.CreateTrayIcon(mode);
                Icon oldIcon = _currentIcon;
                _currentIcon = newIcon;
                _notifyIcon.Icon = newIcon;
                if (oldIcon != null)
                {
                    oldIcon.Dispose();
                }
                _lastMode = mode;
            }

            string statusText;
            string tooltip;
            switch (mode)
            {
                case ActiveNetworkMode.WifiOnly:
                    string wifiConn = snapshot.Wifi.IsConnected ? "متصل" : "در انتظار اتصال";
                    statusText = string.Format("وضعیت: وای‌فای فعال ({0})", wifiConn);
                    tooltip = "NetSwitch — وای‌فای فعال (کلیک: تغییر به سیمی)";
                    break;
                case ActiveNetworkMode.EthernetOnly:
                    string ethConn = snapshot.Ethernet.IsConnected ? "متصل" : "کابل قطع/در انتظار";
                    statusText = string.Format("وضعیت: اینترنت سیمی فعال ({0})", ethConn);
                    tooltip = "NetSwitch — اینترنت سیمی فعال (کلیک: تغییر به وای‌فای)";
                    break;
                case ActiveNetworkMode.BothEnabled:
                    statusText = "وضعیت: هر دو کارت شبکه فعال هستند";
                    tooltip = "NetSwitch — هر دو فعال (کلیک برای سوئیچ)";
                    break;
                case ActiveNetworkMode.BothDisabled:
                    statusText = "وضعیت: هر دو کارت شبکه غیرفعال هستند";
                    tooltip = "NetSwitch — هر دو غیرفعال (کلیک: فعال‌سازی وای‌فای)";
                    break;
                default:
                    statusText = "وضعیت: یکی از آداپتورها در config.json یافت نشد";
                    tooltip = "NetSwitch — خطای نام آداپتور در تنظیمات";
                    break;
            }

            _statusHeaderItem.Text = statusText;
            _notifyIcon.Text = TruncateTooltip(tooltip);
            _wifiOnlyItem.Checked = mode == ActiveNetworkMode.WifiOnly;
            _ethernetOnlyItem.Checked = mode == ActiveNetworkMode.EthernetOnly;
        }

        private async Task TriggerSwitchAsync(AppCommand command)
        {
            if (_isSwitching || _disposed)
            {
                return;
            }

            _isSwitching = true;
            _toggleItem.Enabled = false;
            _wifiOnlyItem.Enabled = false;
            _ethernetOnlyItem.Enabled = false;

            try
            {
                string flag;
                if (command == AppCommand.WifiOnly)
                {
                    flag = "--wifi";
                }
                else if (command == AppCommand.EthernetOnly)
                {
                    flag = "--ethernet";
                }
                else
                {
                    flag = "--toggle";
                }

                ElevationResult elevation = await Task.Run(() =>
                    ElevationHelper.RunSelfElevated(new[] { flag, "--from-tray" }));

                RefreshStatusAndUi(true);

                if (elevation.Status == ElevationStatus.CancelledByUser)
                {
                    if (_config.ShowNotifications)
                    {
                        ToastForm.ShowNonBlocking(
                            "تغییر شبکه لغو شد",
                            "پنجره تایید دسترسی (UAC) لغو گردید.",
                            ToastKind.Info,
                            _config.ToastDurationMs);
                    }
                    return;
                }

                if (elevation.Status == ElevationStatus.Failed)
                {
                    if (_config.ShowNotifications)
                    {
                        ToastForm.ShowNonBlocking(
                            "خطا در اجرای دسترسی مدیر",
                            elevation.ErrorMessage ?? "خطای نامشخص",
                            ToastKind.Error,
                            _config.ToastDurationMs);
                    }
                    return;
                }

                SwitchNotificationPayload evt = IpcHelper.TryReadRecentEvent(TimeSpan.FromSeconds(15));
                if (evt != null && _config.ShowNotifications)
                {
                    ToastForm.ShowNonBlocking(
                        evt.Title,
                        evt.Message,
                        ToastForm.KindFromOutcome(evt.Success, evt.Target),
                        _config.ToastDurationMs);
                }
                else if (elevation.ExitCode != 0 && _config.ShowNotifications)
                {
                    ToastForm.ShowNonBlocking(
                        "خطا در تغییر شبکه",
                        "تغییر وضعیت آداپتور با خطا مواجه شد.",
                        ToastKind.Error,
                        _config.ToastDurationMs);
                }
            }
            finally
            {
                _isSwitching = false;
                if (!_disposed)
                {
                    _toggleItem.Enabled = true;
                    _wifiOnlyItem.Enabled = true;
                    _ethernetOnlyItem.Enabled = true;
                }
            }
        }

        private void CreateDesktopShortcut()
        {
            try
            {
                ShortcutHelper.CreateDesktopToggleShortcut();
                if (_config.ShowNotifications)
                {
                    ToastForm.ShowNonBlocking(
                        "شورتکات ساخته شد",
                        "شورتکات «NetSwitch Toggle» روی دسکتاپ ایجاد شد.",
                        ToastKind.Info,
                        _config.ToastDurationMs);
                }
            }
            catch (Exception ex)
            {
                ToastForm.ShowNonBlocking(
                    "خطا در ساخت شورتکات",
                    ex.Message,
                    ToastKind.Error,
                    _config.ToastDurationMs);
            }
        }

        private void ToggleStartup()
        {
            try
            {
                bool next = !ShortcutHelper.IsStartupEnabled();
                ShortcutHelper.SetStartupEnabled(next);
                _startupItem.Checked = next;

                if (_config.ShowNotifications)
                {
                    ToastForm.ShowNonBlocking(
                        next ? "اجرای خودکار فعال شد" : "اجرای خودکار غیرفعال شد",
                        next
                            ? "برنامه با شروع ویندوز کنار ساعت باز می‌شود."
                            : "اجرای خودکار از Startup ویندوز حذف شد.",
                        ToastKind.Info,
                        _config.ToastDurationMs);
                }
            }
            catch (Exception ex)
            {
                ToastForm.ShowNonBlocking(
                    "خطا در تنظیم Startup",
                    ex.Message,
                    ToastKind.Error,
                    _config.ToastDurationMs);
            }
        }

        private void ExitApplication()
        {
            _notifyIcon.Visible = false;
            ExitThread();
        }

        private static string TruncateTooltip(string text)
        {
            // NotifyIcon.Text has a hard 63-character limit in Windows Forms.
            return text.Length <= 63 ? text : text.Substring(0, 60) + "...";
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                _disposed = true;
                NetworkChange.NetworkAvailabilityChanged -= OnSystemNetworkChanged;
                NetworkChange.NetworkAddressChanged -= OnSystemNetworkChanged;
                _pollTimer.Stop();
                _pollTimer.Dispose();
                StopTaskbarReadinessWait();
                _refreshWaitHandle.Unregister(null);
                _refreshEvent.Dispose();
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                if (_currentIcon != null)
                {
                    _currentIcon.Dispose();
                }
                _menu.Dispose();
                _uiMarshaler.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
