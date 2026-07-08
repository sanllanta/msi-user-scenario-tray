using System.Drawing;
using UserScenarioTray.Ec;
using UserScenarioTray.MsiCenter;
using UserScenarioTray.Scenarios;

namespace UserScenarioTray;

/// <summary>
/// Headless application context: owns the tray icon, polls the EC for the active
/// User Scenario, keeps the icon + tooltip in sync, and lets the user switch
/// scenarios from the context menu.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(3);

    // Scenarios the user can switch between, in menu order.
    private static readonly UserScenario[] SwitchableScenarios =
    {
        UserScenario.ExtremePerformance,
        UserScenario.Balanced,
        UserScenario.EcoSilent,
    };

    private readonly IEcClient _ec;
    private readonly NotifyIcon _notifyIcon;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _detailItem;
    private readonly Dictionary<UserScenario, ToolStripMenuItem> _scenarioItems = new();

    private Icon? _currentIcon;
    private UserScenario _lastScenario = (UserScenario)(-1);
    private bool _lastWasError;

    private MsiEventWatcher? _eventWatcher;
    private SynchronizationContext? _uiContext;
    private bool _eventsInitialized;

    public TrayApplicationContext()
        : this(new MsiWmiEcClient())
    {
    }

    // Constructor injection keeps the context testable and the transport swappable.
    public TrayApplicationContext(IEcClient ec)
    {
        _ec = ec;

        _statusItem = new ToolStripMenuItem("Starting…") { Enabled = false };
        _detailItem = new ToolStripMenuItem(string.Empty) { Enabled = false, Visible = false };

        var menu = new ContextMenuStrip();
        menu.Items.Add(_statusItem);
        menu.Items.Add(_detailItem);
        menu.Items.Add(new ToolStripSeparator());

        foreach (UserScenario scenario in SwitchableScenarios)
        {
            UserScenario captured = scenario;
            var item = new ToolStripMenuItem(ScenarioMap.DisplayName(scenario), null, (_, _) => ApplyScenario(captured))
            {
                Enabled = false,
            };
            _scenarioItems[scenario] = item;
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Refresh now", null, (_, _) => Poll()));
        menu.Items.Add(new ToolStripMenuItem("Exit", null, (_, _) => ExitApp()));

        _notifyIcon = new NotifyIcon
        {
            Text = "MSI User Scenario",
            Visible = true,
            ContextMenuStrip = menu,
            Icon = ScenarioIcon.Create(UserScenario.Unknown),
        };
        _currentIcon = _notifyIcon.Icon;
        _notifyIcon.DoubleClick += (_, _) => Poll();

        _timer = new System.Windows.Forms.Timer { Interval = (int)PollInterval.TotalMilliseconds };
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        Poll();
    }

    private void Poll()
    {
        if (!_ec.IsSupported)
        {
            ShowError(_ec.StatusMessage ?? "MSI ACPI-WMI interface unavailable.");
            return;
        }

        try
        {
            byte shift = _ec.ReadByte(ScenarioMap.ShiftModeAddress);
            byte superBattery = TryRead(ScenarioMap.SuperBatteryAddress);
            byte fan = TryRead(ScenarioMap.FanModeAddress);

            UserScenario scenario = ScenarioMap.FromEc(shift);
            ShowScenario(scenario, shift, superBattery, fan);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    // Runs on the UI thread from the fallback poll timer. On the first tick the
    // WinForms message loop (and its SynchronizationContext) is running, so we
    // start the MSI_Event subscription here; hotkey-driven scenario changes then
    // refresh the tray instantly instead of waiting for the next poll.
    private void OnTick()
    {
        if (!_eventsInitialized)
        {
            _eventsInitialized = true;
            _uiContext = SynchronizationContext.Current;
            StartEventWatcher();
        }

        Poll();
    }

    private void StartEventWatcher()
    {
        _eventWatcher = new MsiEventWatcher();
        if (_eventWatcher.IsActive)
        {
            _eventWatcher.Triggered += OnMsiEventTriggered;
        }
    }

    private void OnMsiEventTriggered()
    {
        // Triggered fires on a background WMI thread; hop back to the UI thread.
        _uiContext?.Post(_ => Poll(), null);
    }

    private byte TryRead(byte address)
    {
        try
        {
            return _ec.ReadByte(address);
        }
        catch
        {
            return 0;
        }
    }

    private void ApplyScenario(UserScenario scenario)
    {
        if (!ScenarioMap.TryGetPreset(scenario, out ScenarioMap.ScenarioPreset preset))
        {
            return;
        }

        try
        {
            // Match MSI Center: set the shift mode, then super battery (preserving
            // the high nibble). Fan mode stays on auto for all three scenarios.
            _ec.WriteByte(ScenarioMap.ShiftModeAddress, preset.ShiftMode);

            byte current = _ec.ReadByte(ScenarioMap.SuperBatteryAddress);
            byte highNibble = (byte)(current & 0xF0);
            byte updated = preset.SuperBattery
                ? (byte)(highNibble | ScenarioMap.SuperBatteryOnMask)
                : highNibble;
            _ec.WriteByte(ScenarioMap.SuperBatteryAddress, updated);

            // Best-effort: mirror the selection into MSI Center's own state so its UI
            // reflects the change (it reads the scenario from the registry, not the EC).
            bool mcSynced = MsiCenterState.TrySetMode(preset.McMode);

            Poll();

            string name = ScenarioMap.DisplayName(scenario);
            string detail = mcSynced ? $"Switched to {name}" : $"Switched to {name} (MSI Center not synced)";
            _notifyIcon.ShowBalloonTip(1500, "MSI User Scenario", detail, ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            _notifyIcon.ShowBalloonTip(3000, "MSI User Scenario",
                $"Failed to switch: {ex.Message}", ToolTipIcon.Error);
        }
    }

    private void ShowScenario(UserScenario scenario, byte shift, byte superBattery, byte fan)
    {
        string name = ScenarioMap.DisplayName(scenario);

        _statusItem.Text = $"Scenario: {name}";
        _detailItem.Visible = true;
        _detailItem.Text = $"EC 0xD2={shift:X2}  0xEB={superBattery:X2}  0xD4={fan:X2}";

        _notifyIcon.Text = Truncate($"MSI User Scenario: {name}", 63);

        foreach ((UserScenario s, ToolStripMenuItem item) in _scenarioItems)
        {
            item.Enabled = true;
            item.Checked = s == scenario;
        }

        if (scenario != _lastScenario || _lastWasError)
        {
            SwapIcon(ScenarioIcon.Create(scenario));
            _lastScenario = scenario;
            _lastWasError = false;
        }
    }

    private void ShowError(string message)
    {
        _statusItem.Text = "Scenario: unavailable";
        _detailItem.Visible = true;
        _detailItem.Text = Truncate(message, 80);
        _notifyIcon.Text = Truncate($"MSI User Scenario: unavailable — {message}", 63);

        foreach (ToolStripMenuItem item in _scenarioItems.Values)
        {
            item.Enabled = false;
            item.Checked = false;
        }

        if (!_lastWasError)
        {
            SwapIcon(ScenarioIcon.Create(UserScenario.Unknown));
            _lastScenario = (UserScenario)(-1);
            _lastWasError = true;
        }
    }

    private void SwapIcon(Icon icon)
    {
        _notifyIcon.Icon = icon;
        _currentIcon?.Dispose();
        _currentIcon = icon;
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];

    private void ExitApp()
    {
        _notifyIcon.Visible = false;
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Stop();
            _timer.Dispose();
            _eventWatcher?.Dispose();
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _currentIcon?.Dispose();
            _ec.Dispose();
        }

        base.Dispose(disposing);
    }
}
