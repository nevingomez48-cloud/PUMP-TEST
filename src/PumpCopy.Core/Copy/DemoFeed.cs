using PumpCopy.Core.Config;
using PumpCopy.Core.Pump;
using PumpCopy.Core.Tracking;
using Solnet.Wallet.Utilities;

namespace PumpCopy.Core.Copy;

// synthetic leader activity so the ui shows life without keys or funds.
// keeps its own virtual curves per mint, so paper fills stay consistent
// with what the "leaders" did.
public class DemoFeed
{
    private class SimMint
    {
        public ulong VSol = 30_000_000_000;
        public ulong VTok = 1_073_000_000_000_000;
        public ulong LeaderTokens;
    }

    private readonly Dictionary<string, SimMint> _mints = new();
    private readonly List<LeaderConfig> _leaders = new();
    private readonly Random _rnd = new();
    private CancellationTokenSource? _cts;

    public event Action<LeaderTrade, LeaderConfig>? Trade;

    public DemoFeed()
    {
        CurveProvider = m => Task.FromResult(GetCurve(m));
        for (int i = 0; i < 3; i++)
            _mints[RandomMint()] = new SimMint();
    }

    public Func<string, Task<BondingCurveAccount?>> CurveProvider { get; }

    public void Start(IEnumerable<LeaderConfig> leaders)
    {
        _leaders.AddRange(leaders.Where(l => l.Enabled));
        if (_leaders.Count == 0)
            _leaders.Add(new LeaderConfig { Address = "demo-whale", Alias = "demo-whale" });

        _cts = new CancellationTokenSource();
        _ = LoopAsync(_cts.Token);
        Logging.Log.Info($"demo feed on, {_leaders.Count} synthetic leader(s), {_mints.Count} mints");
    }

    public void Stop()
    {
        _cts?.Cancel();
        _cts = null;
    }

    private BondingCurveAccount? GetCurve(string mint)
    {
        return _mints.TryGetValue(mint, out var s)
            ? new BondingCurveAccount { VirtualSolReserves = s.VSol, VirtualTokenReserves = s.VTok }
            : null;
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_rnd.Next(3000, 9000), ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try { Step(); }
            catch (Exception ex) { Logging.Log.Dbg($"demo step: {ex.Message}"); }
        }
    }

    private void Step()
    {
        var leader = _leaders[_rnd.Next(_leaders.Count)];
        var mint = _mints.Keys.ElementAt(_rnd.Next(_mints.Count));
        var sim = _mints[mint];

        bool isBuy = sim.LeaderTokens == 0 || _rnd.Next(100) < 65;
        ulong sol;
        ulong tokens;

        if (isBuy)
        {
            sol = (ulong)((_rnd.NextDouble() * 3 + 0.6) * 1e9);
            tokens = CurveMath.QuoteBuyTokens(sim.VSol, sim.VTok, sol);
            if (tokens == 0) return;
            (sim.VSol, sim.VTok) = CurveMath.AfterBuy(sim.VSol, sim.VTok, sol, tokens);
            sim.LeaderTokens += tokens;
        }
        else
        {
            bool full = _rnd.Next(100) < 30;
            tokens = full ? sim.LeaderTokens : sim.LeaderTokens * (ulong)_rnd.Next(20, 60) / 100;
            if (tokens == 0) return;
            sol = CurveMath.QuoteSellSol(sim.VSol, sim.VTok, tokens);
            (sim.VSol, sim.VTok) = CurveMath.AfterSell(sim.VSol, sim.VTok, sol, tokens);
            sim.LeaderTokens -= tokens;
        }

        var trade = new LeaderTrade(
            "demo-" + Guid.NewGuid().ToString("n")[..12],
            leader.Address,
            mint,
            isBuy,
            sol,
            tokens,
            sim.VSol,
            sim.VTok,
            DateTimeOffset.Now.ToUnixTimeSeconds());

        Trade?.Invoke(trade, leader);
    }

    private string RandomMint()
    {
        var bytes = new byte[32];
        _rnd.NextBytes(bytes);
        return Encoders.Base58.EncodeData(bytes);
    }
}
