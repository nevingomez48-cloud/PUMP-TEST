using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using PumpCopy.Core.Logging;

namespace PumpCopy.App;

public class LogLineVm
{
    public string Line { get; init; } = "";
    public Brush Brush { get; init; } = Brushes.Gray;
}

public partial class MainWindow : Window
{
    private const int LogCap = 2000;
    private readonly ObservableCollection<LogLineVm> _logLines = new();

    private static readonly SolidColorBrush InfoBrush = new(Color.FromRgb(0xD6, 0xD9, 0xDD));
    private static readonly SolidColorBrush WarnBrush = new(Color.FromRgb(0xE8, 0xB3, 0x3E));
    private static readonly SolidColorBrush ErrBrush = new(Color.FromRgb(0xEF, 0x53, 0x50));
    private static readonly SolidColorBrush DbgBrush = new(Color.FromRgb(0x8B, 0x90, 0x96));
    private static readonly SolidColorBrush BuyBrush = new(Color.FromRgb(0x23, 0xD5, 0xA0));

    public MainWindow()
    {
        InitializeComponent();
        LogView.ItemsSource = _logLines;
        Log.Entry += OnLogEntry;
        Log.Info("ui ready");
    }

    private void OnLogEntry(LogEntry entry)
    {
        var line = new LogLineVm
        {
            Line = $"[{entry.Time:HH:mm:ss}] {entry.Message}",
            Brush = PickBrush(entry),
        };

        Dispatcher.BeginInvoke(() =>
        {
            _logLines.Add(line);
            if (_logLines.Count > LogCap)
                _logLines.RemoveAt(0);
            if (AutoscrollCheck.IsChecked == true && _logLines.Count > 0)
                LogView.ScrollIntoView(_logLines[_logLines.Count - 1]);
        });
    }

    private static Brush PickBrush(LogEntry e)
    {
        return e.Level switch
        {
            LogLevel.Err => ErrBrush,
            LogLevel.Warn => WarnBrush,
            LogLevel.Dbg => DbgBrush,
            // buys/copies read nicer in accent color
            LogLevel.Info when e.Message.StartsWith("copy [") || e.Message.StartsWith("leader trade") => BuyBrush,
            _ => InfoBrush,
        };
    }

    private void OnClearLogClick(object sender, RoutedEventArgs e) => _logLines.Clear();

    private void OnStartClick(object sender, RoutedEventArgs e)
    {
        // wired in BotHost step
    }

    private void OnStopClick(object sender, RoutedEventArgs e)
    {
    }

    protected override void OnClosed(EventArgs e)
    {
        Log.Entry -= OnLogEntry;
        Log.Flush();
        base.OnClosed(e);
    }
}
