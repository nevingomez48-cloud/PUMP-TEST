using System.IO;
using PumpCopy.Core.Config;
using PumpCopy.Core.Logging;
using PumpCopy.Core.Copy;
using PumpCopy.Core.Pump;
using PumpCopy.Core.Solana;
using PumpCopy.Core.Tracking;
using Solnet.Wallet;

namespace PumpCopy.App;

// glue between core services and the ui thread
public class BotHost
{
    private readonly ConfigStore _store;
    private WalletTrackerService? _tracker;
    private CopyEngine? _engine;
    private DemoFeed? _demo;

    public BotConfig Config { get; private set; }
    public PositionStore Positions { get; } = new();
    public RpcPool? Pool { get; private set; }
    public bool Running { get; private set; }

    public event Action<CopyRecord>? Record;
    public event Action? StatsChanged;
    public event Action<bool>? ConnectionChanged;

    public BotHost(ConfigStore store, BotConfig config)
    {
        _store = store;
        Config = config;
    }

    public async Task<string?> StartAsync()
    {
        if (Running)
            return null;

        Log.Init(min: ParseLevel(Config.LogLevel));
        Log.FileEnabled = Config.Logging;
        Log.Info($"starting, mode={(Config.Paper ? "paper" : "live")}, leaders={Config.Leaders.Count(l => l.Enabled)}");

        Pool = new RpcPool(new[] { Config.Rpc1, Config.Rpc2 }, Config.UseProxy ? Config.Proxy : null);
        if (!await Pool.ProbeAsync())
            return "both rpc endpoints unreachable";

        Account? trader = null;
        if (!Config.Paper)
        {
            trader = LoadTrader();
            if (trader == null)
                return "no trading key loaded (check config / key file)";
            Log.Info($"trader: {trader.PublicKey.Key[..8]}...");
        }

        var curves = new CurveService(Pool);
        Func<string, Task<BondingCurveAccount?>> curveSource = curves.GetAsync;
        if (Config.DemoFeed && Config.Paper)
        {
            _demo = new DemoFeed();
            _demo.Trade += (trade, leader) => _ = SafeHandleAsync(trade, leader);
            curveSource = _demo.CurveProvider;
        }

        var paper = new PaperBroker(curveSource);
        ITradeExecutor? executor = trader == null ? null : new PumpExecutor(Pool, curves, trader);

        _engine = new CopyEngine(Config, Positions, paper, curves, executor);
        _engine.Executed += r => Record?.Invoke(r);

        _tracker = new WalletTrackerService(Pool);
        _tracker.TradeDetected += (trade, leader) => _ = SafeHandleAsync(trade, leader);
        _tracker.ConnectionChanged += ok => ConnectionChanged?.Invoke(ok);
        await _tracker.StartAsync(Config.Leaders, Config.Rpc1, Config.UseProxy ? Config.Proxy : null);
        _demo?.Start(Config.Leaders);

        Positions.Changed += () => StatsChanged?.Invoke();
        Running = true;
        return null;
    }

    public async Task StopAsync()
    {
        if (!Running)
            return;
        Running = false;
        _demo?.Stop();
        _demo = null;
        if (_tracker != null)
            await _tracker.StopAsync();
        _tracker = null;
        _engine = null;
        Log.Info("bot stopped");
    }

    public void ApplyConfig(BotConfig cfg)
    {
        Config = cfg;
        if (_engine != null)
            _engine.Config = cfg;
    }

    public void SaveConfig()
    {
        _store.Save(Config);
    }

    private async Task SafeHandleAsync(LeaderTrade trade, LeaderConfig leader)
    {
        try
        {
            if (_engine != null)
                await _engine.HandleAsync(trade, leader);
        }
        catch (Exception ex)
        {
            Log.Err($"copy pipeline: {ex.Message}");
        }
    }

    private Account? LoadTrader()
    {
        try
        {
            if (Config.KeyMode == "seeds" && !string.IsNullOrWhiteSpace(Config.Mnemonic))
                return KeyFileLoader.FromMnemonic(Config.Mnemonic, Config.DerivIndex);

            var path = Config.KeyFile;
            if (!Path.IsPathRooted(path))
                path = Path.Combine(AppContext.BaseDirectory, path);
            return KeyFileLoader.LoadKeys(path).FirstOrDefault();
        }
        catch (Exception ex)
        {
            Log.Err($"key load: {ex.Message}");
            return null;
        }
    }

    private static LogLevel ParseLevel(string s) => s.ToLowerInvariant() switch
    {
        "dbg" or "debug" => LogLevel.Dbg,
        "warn" => LogLevel.Warn,
        "err" or "error" => LogLevel.Err,
        _ => LogLevel.Info,
    };
}
