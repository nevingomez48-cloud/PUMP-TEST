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

    public async Task<(bool Ok, string? Error, string? Signature)> BuyAsync(string mint, ulong solLamports, int slippageBps, ulong priorityFee)
    {
        var res = await _client.BuyAsync(mint, solLamports, slippageBps, priorityFee);
        if (res.Ok && res.Signature != null)
            _ = ConfirmAsync(res.Signature, $"buy {mint[..6]}");
        return res;
    }

    public async Task<(bool Ok, string? Error, string? Signature)> SellAsync(string mint, ulong tokens, int slippageBps, ulong priorityFee, bool closeAta)
    {
        var res = await _client.SellAsync(mint, tokens, slippageBps, priorityFee, closeAta);
        if (res.Ok && res.Signature != null)
            _ = ConfirmAsync(res.Signature, $"sell {mint[..6]}");
        return res;
    }

    // skipPreflight means failures only show up on chain; poll a bit so the
    // operator sees them in the log instead of wondering
    private async Task ConfirmAsync(string signature, string what)
    {
        for (int i = 0; i < 8; i++)
        {
            await Task.Delay(2500);
            try
            {
                var st = await _client.Rpc.GetSignatureStatusesAsync(new List<string> { signature });
                var info = st.Result?.Value?.FirstOrDefault();
                if (info == null) continue;
                if (info.Error != null)
                {
                    Logging.Log.Warn($"{what}: tx {signature[..12]}... FAILED on chain: {System.Text.Json.JsonSerializer.Serialize(info.Error)}");
                    return;
                }
                if (info.ConfirmationStatus is "confirmed" or "finalized")
                {
                    Logging.Log.Info($"{what}: tx {signature[..12]}... confirmed");
                    return;
                }
            }
            catch
            {
                return;
            }
        }
        Logging.Log.Dbg($"{what}: tx {signature[..12]}... no confirmation seen");
    }
}
