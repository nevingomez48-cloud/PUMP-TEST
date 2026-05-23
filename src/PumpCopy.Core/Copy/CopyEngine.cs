using PumpCopy.Core.Config;
using PumpCopy.Core.Pump;
using PumpCopy.Core.Tracking;

namespace PumpCopy.Core.Copy;

// filters -> sizing -> paper or live fill -> positions
public class CopyEngine
{
    private readonly PositionStore _positions;
    private readonly PaperBroker _paper;
    private readonly CurveService _curves;
    private readonly ITradeExecutor? _executor;
    private readonly Random _rnd = new();

    public BotConfig Config { get; set; }
    public event Action<CopyRecord>? Executed;

    public CopyEngine(BotConfig cfg, PositionStore positions, PaperBroker paper, CurveService curves, ITradeExecutor? executor)
    {
        Config = cfg;
        _positions = positions;
        _paper = paper;
        _curves = curves;
        _executor = executor;
    }

    public async Task HandleAsync(LeaderTrade trade, LeaderConfig leader)
    {
        var cfg = Config;
        var alias = leader.AliasOrAddr();

        if (cfg.DelayMs > 0)
            await Task.Delay(_rnd.Next(cfg.DelayMs));

        if (trade.IsBuy)
            await HandleBuyAsync(trade, leader, alias, cfg);
        else
            await HandleSellAsync(trade, leader, alias, cfg);
    }

    private async Task HandleBuyAsync(LeaderTrade trade, LeaderConfig leader, string alias, BotConfig cfg)
    {
        double leaderSol = trade.SolAmount / 1e9;

        if (trade.SolAmount < (ulong)(cfg.MinLeaderSol * 1e9m))
        {
            Emit(alias, trade, 0, $"skipped: leader size {leaderSol:0.####} < min {cfg.MinLeaderSol}");
            return;
        }

        var pos = _positions.Get(trade.Mint);
        if (pos == null && _positions.Open.Count >= cfg.MaxPositions)
        {
            Emit(alias, trade, 0, $"skipped: max positions {cfg.MaxPositions}");
            return;
        }

        if (cfg.SkipMigrated)
        {
            var curve = await _curves.GetAsync(trade.Mint);
            if (curve != null && curve.Complete)
            {
                Emit(alias, trade, 0, "skipped: migrated");
                return;
            }
        }

        var solIn = SizeCalculator.BuySolLamports(cfg, leader, trade.SolAmount);
        if (solIn == 0)
        {
            Emit(alias, trade, 0, "skipped: dust size");
            return;
        }

        if (cfg.Paper || _executor == null)
        {
            var fill = await _paper.BuyAsync(trade.Mint, solIn);
            if (!fill.Ok)
            {
                Emit(alias, trade, 0, $"paper fail: {fill.Error}");
                return;
            }
            _positions.ApplyBuy(trade.Mint, fill.Tokens, solIn, trade.TokenAmount);
            Emit(alias, trade, fill.SolLamports / 1e9, $"paper buy {fill.Tokens / 1e6:0.##} tok @ {fill.PriceSol:0.########}");
            return;
        }

        var (ok, err, sig) = await _executor.BuyAsync(trade.Mint, solIn, cfg.SlippageBps, cfg.PriorityFee);
        if (!ok)
        {
            Emit(alias, trade, 0, $"buy error: {err}");
            return;
        }
        // real balance tracking is optimistic here, confirmed amounts come later
        var q = await _paper.BuyAsync(trade.Mint, solIn);
        _positions.ApplyBuy(trade.Mint, q?.Tokens ?? 0, solIn, trade.TokenAmount);
        Emit(alias, trade, solIn / 1e9, $"sent {Sig(sig)}");
    }

    private async Task HandleSellAsync(LeaderTrade trade, LeaderConfig leader, string alias, BotConfig cfg)
    {
        if (!cfg.CopySells)
            return;

        var pos = _positions.Get(trade.Mint);
        if (pos == null || pos.Tokens == 0)
            return;

        var tokens = SizeCalculator.SellTokens(trade, pos);
        if (tokens == 0)
            return;

        if (cfg.Paper || _executor == null)
        {
            var fill = await _paper.SellAsync(trade.Mint, tokens);
            if (!fill.Ok)
            {
                Emit(alias, trade, 0, $"paper fail: {fill.Error}");
                return;
            }
            var pnl = _positions.ApplySell(trade.Mint, tokens, fill.SolLamports, trade.TokenAmount);
            Emit(alias, trade, fill.SolLamports / 1e9, $"paper sell pnl {pnl / 1e9:+0.####;-0.####}");
            return;
        }

        var fullExit = pos.Tokens == tokens;
        var (ok, err, sig) = await _executor.SellAsync(trade.Mint, tokens, cfg.SlippageBps, cfg.PriorityFee, fullExit);
        if (!ok)
        {
            Emit(alias, trade, 0, $"sell error: {err}");
            return;
        }
        var q = await _paper.SellAsync(trade.Mint, tokens);
        _positions.ApplySell(trade.Mint, tokens, q?.SolLamports ?? 0, trade.TokenAmount);
        Emit(alias, trade, 0, $"sent {Sig(sig)}");
    }

    private void Emit(string alias, LeaderTrade trade, double ourSol, string status)
    {
        Logging.Log.Info($"copy [{alias}] {(trade.IsBuy ? "BUY " : "SELL")} {trade.Mint[..8]}... -> {status}");
        Executed?.Invoke(new CopyRecord(DateTime.Now, alias, trade.IsBuy, trade.Mint, trade.SolAmount / 1e9, ourSol, status));
    }

    private static string Sig(string? s) => string.IsNullOrEmpty(s) ? "tx" : s[..Math.Min(12, s.Length)] + "...";
}
