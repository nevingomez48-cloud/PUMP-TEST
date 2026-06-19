using Solgrid.Pumpfun.Client;

namespace PumpCopy.Core.Copy;

// live execution delegated to the sdk client: it picks v1/v2 by quote mint
// and routes migrated coins through pumpswap
public class PumpExecutor : ITradeExecutor
{
    private readonly PumpClient _client;

    public PumpExecutor(PumpClient client)
    {
        _client = client;
    }

    public Task<(bool Ok, string? Error, string? Signature)> BuyAsync(string mint, ulong solLamports, int slippageBps, ulong priorityFee)
        => _client.BuyAsync(mint, solLamports, slippageBps, priorityFee);

    public Task<(bool Ok, string? Error, string? Signature)> SellAsync(string mint, ulong tokens, int slippageBps, ulong priorityFee, bool closeAta)
        => _client.SellAsync(mint, tokens, slippageBps, priorityFee, closeAta);
}
