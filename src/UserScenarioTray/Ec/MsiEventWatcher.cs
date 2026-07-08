using System.Management;

namespace UserScenarioTray.Ec;

/// <summary>
/// Subscribes to MSI's ACPI-WMI event (<c>MSI_Event</c>) so the tray can refresh
/// the instant the firmware reports a change (e.g. the scenario/Fn hotkey),
/// instead of waiting for the next poll.
///
/// This is a best-effort enhancement: if the subscription can't be created the
/// app still works via polling. Events arrive on a background WMI thread, so the
/// consumer must marshal any UI work back to the UI thread.
/// </summary>
internal sealed class MsiEventWatcher : IDisposable
{
    private const string ScopePath = @"\\.\root\wmi";
    private const string EventClass = "MSI_Event";

    private readonly ManagementEventWatcher? _watcher;

    /// <summary>Raised on a background thread whenever an <c>MSI_Event</c> arrives.</summary>
    public event Action? Triggered;

    public bool IsActive { get; }

    public string? StatusMessage { get; }

    public MsiEventWatcher()
    {
        try
        {
            var scope = new ManagementScope(ScopePath);
            scope.Connect();

            _watcher = new ManagementEventWatcher(scope, new EventQuery($"SELECT * FROM {EventClass}"));
            _watcher.EventArrived += OnEventArrived;
            _watcher.Start();
            IsActive = true;
        }
        catch (Exception ex)
        {
            IsActive = false;
            StatusMessage = ex.Message;
        }
    }

    private void OnEventArrived(object sender, EventArrivedEventArgs e) => Triggered?.Invoke();

    public void Dispose()
    {
        if (_watcher is null)
        {
            return;
        }

        _watcher.EventArrived -= OnEventArrived;
        try
        {
            _watcher.Stop();
        }
        catch
        {
            // Ignore failures while tearing down the subscription during shutdown.
        }

        _watcher.Dispose();
    }
}
