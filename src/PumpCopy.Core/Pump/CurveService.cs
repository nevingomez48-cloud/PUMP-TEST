using Solgrid.Pumpfun.Accounts;
using Solgrid.Pumpfun.Client;

namespace PumpCopy.Core.Pump;

// thin adapter over the sdk client so the rest of core does not change shape
public class CurveService
{
    private readonly PumpClient _client;

    public CurveService(PumpClient client)
    {
        _client = client;
    }

    public async Task<BondingCurve?> GetAsync(string mint)
        => (await _client.GetCoinStateAsync(mint))?.Curve;

    public Task<CoinState?> GetStateAsync(string mint)
        => _client.GetCoinStateAsync(mint);
}
