using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PumpCopy.Core.Config;

namespace PumpCopy.App.Views;

public partial class ConfigView : UserControl
{
    private readonly BotHost _host;
    private bool _loading;

    private static readonly ulong[] FeePresets = { 50_000, 100_000, 500_000, 1_000_000 };

    public ConfigView(BotHost host)
    {
        InitializeComponent();
        _host = host;
        LoadFrom(host.Config);
    }

    public void LoadFrom(BotConfig c)
    {
        _loading = true;
        KeysRadio.IsChecked = c.KeyMode != "seeds";
        SeedsRadio.IsChecked = c.KeyMode == "seeds";
        KeyFileBox.Text = c.KeyFile;
        MnemonicBox.Text = c.Mnemonic;
        DerivBox.Text = c.DerivIndex.ToString();

        Rpc1Box.Text = c.Rpc1;
        Rpc2Box.Text = c.Rpc2;
        UseProxyCheck.IsChecked = c.UseProxy;
        ProxyBox.Text = c.Proxy;

        PaperCheck.IsChecked = c.Paper;
        SizeModeCombo.SelectedIndex = c.SizeMode == "mult" ? 1 : 0;
        FeeCombo.SelectedIndex = FeePresets.ToList().IndexOf(c.PriorityFee) is var i and >= 0 ? i : 1;
        FixedSolBox.Text = c.FixedSol.ToString(CultureInfo.InvariantCulture);
        MultBox.Text = c.Multiplier.ToString(CultureInfo.InvariantCulture);
        MaxOurSolBox.Text = c.MaxOurSol.ToString(CultureInfo.InvariantCulture);
        SlippageSlider.Value = c.SlippageBps / 100.0;
        MaxPosBox.Text = c.MaxPositions.ToString();
        MinLeaderBox.Text = c.MinLeaderSol.ToString(CultureInfo.InvariantCulture);
        DelayBox.Text = c.DelayMs.ToString();
        CopySellsCheck.IsChecked = c.CopySells;
        SkipMigratedCheck.IsChecked = c.SkipMigrated;

        LoggingCheck.IsChecked = c.Logging;
        LevelCombo.SelectedIndex = c.LogLevel switch { "dbg" => 0, "warn" => 2, "err" => 3, _ => 1 };
        DemoFeedCheck.IsChecked = c.DemoFeed;
        _loading = false;
    }

    private void OnSlippageChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || SlippageLabel == null)
            return;
        SlippageLabel.Text = $"slippage: {SlippageSlider.Value:0.#}%";
    }

    private void OnBrowseKeysClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "text files|*.txt|all files|*.*", Title = "keys file" };
        if (dlg.ShowDialog() == true)
            KeyFileBox.Text = dlg.FileName;
    }

    private void OnReloadClick(object sender, RoutedEventArgs e)
    {
        LoadFrom(_host.Config);
        SavedHint.Text = "reloaded from memory";
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var c = _host.Config;

        c.KeyMode = SeedsRadio.IsChecked == true ? "seeds" : "keys";
        c.KeyFile = KeyFileBox.Text.Trim();
        c.Mnemonic = MnemonicBox.Text.Trim();
        c.DerivIndex = ParseInt(DerivBox.Text, 0);

        c.Rpc1 = Rpc1Box.Text.Trim();
        c.Rpc2 = Rpc2Box.Text.Trim();
        c.UseProxy = UseProxyCheck.IsChecked == true;
        c.Proxy = ProxyBox.Text.Trim();

        c.Paper = PaperCheck.IsChecked == true;
        c.SizeMode = SizeModeCombo.SelectedIndex == 1 ? "mult" : "fixed";
        c.PriorityFee = FeeCombo.SelectedIndex is >= 0 and < 4 ? FeePresets[FeeCombo.SelectedIndex] : 100_000;
        c.FixedSol = ParseDec(FixedSolBox.Text, 0.1m);
        c.Multiplier = ParseDec(MultBox.Text, 1.0m);
        c.MaxOurSol = ParseDec(MaxOurSolBox.Text, 1.0m);
        c.SlippageBps = (int)Math.Round(SlippageSlider.Value * 100);
        c.MaxPositions = Math.Max(1, ParseInt(MaxPosBox.Text, 5));
        c.MinLeaderSol = ParseDec(MinLeaderBox.Text, 0.5m);
        c.DelayMs = Math.Max(0, ParseInt(DelayBox.Text, 0));
        c.CopySells = CopySellsCheck.IsChecked == true;
        c.SkipMigrated = SkipMigratedCheck.IsChecked == true;

        c.Logging = LoggingCheck.IsChecked == true;
        c.LogLevel = LevelCombo.SelectedIndex switch { 0 => "dbg", 2 => "warn", 3 => "err", _ => "info" };
        c.DemoFeed = DemoFeedCheck.IsChecked == true;

        if (string.IsNullOrWhiteSpace(c.Rpc1))
        {
            MessageBox.Show("RPC 1 is empty", "PumpCopy", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _host.ApplyConfig(c);
        _host.SaveConfig();
        SavedHint.Text = $"saved {DateTime.Now:HH:mm:ss}";
        Core.Logging.Log.Info("config saved");
    }

    private static decimal ParseDec(string s, decimal def)
        => decimal.TryParse(s.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : def;

    private static int ParseInt(string s, int def)
        => int.TryParse(s, out var v) ? v : def;
}
