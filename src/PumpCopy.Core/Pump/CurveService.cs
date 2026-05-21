using PumpCopy.Core.Solana;
using Solnet.Wallet;

namespace PumpCopy.Core.Pump;

public class CurveService
{
    private readonly RpcPool _rpc;

    public CurveService(RpcPool rpc)
    {
        _rpc = rpc;
    }

    public async Task<BondingCurveAccount?> GetAsync(string mint)
    {
        var curveAddr = PdaLookup.BondingCurve(new PublicKey(mint));
        var res = await _rpc.GetAccountInfoAsync(curveAddr.Key);
        if (!res.WasSuccessful || res.Result?.Value?.Data == null || res.Result.Value.Data.Count == 0)
            return null;

        try
        {
            return BondingCurveAccount.Deserialize(Convert.FromBase64String(res.Result.Value.Data[0]));
        }
        catch (Exception ex)
        {
            Logging.Log.Warn($"curve decode {mint[..8]}: {ex.Message}");
            return null;
        }
    }
}
