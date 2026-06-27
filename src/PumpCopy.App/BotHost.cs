using System.IO;
using PumpCopy.Core.Config;
using PumpCopy.Core.Logging;
using PumpCopy.Core.Copy;
using PumpCopy.Core.Pump;
using PumpCopy.Core.Solana;
using PumpCopy.Core.Tracking;
using Solgrid.Pumpfun.Client;
using Solgrid.Pumpfun.Accounts;
using Solgrid.Pumpfun.Events;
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

        Pool = new RpcPool(Config.Rpcs, ProxyUrl());
        if (!await Pool.ProbeAsync())
            return "all rpc endpoints unreachable";

        Account? trader = null;
        if (!Config.Paper)
        {
            trader = LoadTrader();
            if (trader == null)
                return "no trading key loaded (check wallet tab / key file)";
            Log.Info($"trader: {trader.PublicKey.Key[..8]}...");
        }

        var pumpClient = new PumpClient(Pool.ActiveClient, trader);
        Pool.Failover += _ =>
        {
            // sdk client holds a bare rpc reference, rebuild after failover
            pumpClient = new PumpClient(Pool.ActiveClient, trader);
            if (_engine != null)
                _engine.Executor = trader == null ? null : new PumpExecutor(pumpClient);
        };

        var curves = new CurveService(pumpClient);
        Func<string, Task<BondingCurve?>> curveSource = curves.GetAsync;
        if (Config.DemoFeed && Config.Paper)
        {
            _demo = new DemoFeed();
            _demo.Trade += (trade, leader) => _ = SafeHandleAsync(trade, leader);
            curveSource = _demo.CurveProvider;
        }

        var paper = new PaperBroker(curveSource);
        ITradeExecutor? executor = trader == null ? null : new PumpExecutor(pumpClient);

        _engine = new CopyEngine(Config, Positions, paper, curves, executor);
        _engine.Executed += r => Record?.Invoke(r);

        _tracker = new WalletTrackerService(Pool, pumpClient);
        _tracker.TradeDetected += (trade, leader) => _ = SafeHandleAsync(trade, leader);
        _tracker.ConnectionChanged += ok => ConnectionChanged?.Invoke(ok);
        await _tracker.StartAsync(Config.Leaders, Config.Rpcs[0], ProxyUrl());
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

    private async Task SafeHandleAsync(TradeEvent trade, LeaderConfig leader)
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
            var wallets = WalletStore.Load(WalletStore.ResolvePath(Config.KeyFile));
            if (wallets.Count == 0)
                return null;
            var idx = Math.Min(Config.TradingWallet, wallets.Count - 1);
            return wallets[idx];
        }
        catch (Exception ex)
        {
            Log.Err($"key load: {ex.Message}");
            return null;
        }
    }

    public string? ProxyUrl()
        => Config.UseProxy && Config.Proxies.Count > 0
            ? Config.Proxies[Math.Min(Config.ActiveProxy, Config.Proxies.Count - 1)]
            : null;

    // short-lived pool for ui actions while the bot is stopped
    public async Task<Dictionary<string, double>> GetBalancesAsync(IEnumerable<string> pubkeys)
    {
        var result = new Dictionary<string, double>();
        var pool = Pool ?? new RpcPool(Config.Rpcs, ProxyUrl());
        foreach (var key in pubkeys)
        {
            var res = await pool.CallAsync(cl => cl.GetBalanceAsync(key), "getBalance");
            result[key] = res.WasSuccessful && res.Result?.Value != null ? res.Result.Value / 1e9 : double.NaN;
        }
        return result;
    }

    private static LogLevel ParseLevel(string s) => s.ToLowerInvariant() switch
    {
        "dbg" or "debug" => LogLevel.Dbg,
        "warn" => LogLevel.Warn,
        "err" or "error" => LogLevel.Err,
        _ => LogLevel.Info,
    };
}
