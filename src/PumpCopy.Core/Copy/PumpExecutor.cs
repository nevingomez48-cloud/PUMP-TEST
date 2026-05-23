using PumpCopy.Core.Pump;
using PumpCopy.Core.Solana;
using Solnet.Programs;
using Solnet.Rpc.Builders;
using Solnet.Rpc.Types;
using Solnet.Wallet;

namespace PumpCopy.Core.Copy;

// builds, signs and sends real pump.fun txs
public class PumpExecutor : ITradeExecutor
{
    private const ulong BuyCuLimit = 120_000;
    private const ulong SellCuLimit = 120_000;

    private readonly RpcPool _rpc;
    private readonly CurveService _curves;
    private readonly Account _trader;

    public PumpExecutor(RpcPool rpc, CurveService curves, Account trader)
    {
        _rpc = rpc;
        _curves = curves;
        _trader = trader;
    }

    public async Task<(bool Ok, string? Error, string? Signature)> BuyAsync(string mint, ulong solLamports, int slippageBps, ulong priorityFee)
    {
        var curve = await _curves.GetAsync(mint);
        if (curve == null)
            return (false, "curve not found", null);
        if (curve.Complete)
            return (false, "curve migrated", null);

        var mintKey = new PublicKey(mint);
        var tokensOut = CurveMath.QuoteBuyTokens(curve.VirtualSolReserves, curve.VirtualTokenReserves, solLamports);
        if (tokensOut == 0)
            return (false, "zero quote", null);
        var maxSol = solLamports + solLamports * (ulong)slippageBps / 10000;

        var curveAddr = PdaLookup.BondingCurve(mintKey);
        var assocCurve = PdaLookup.AssociatedBondingCurve(curveAddr, mintKey);
        var userAta = AssociatedTokenAccountProgram.DeriveAssociatedTokenAccount(_trader, mintKey);

        var builder = new TransactionBuilder()
            .SetFeePayer(_trader)
            .AddInstruction(ComputeBudgetProgram.SetComputeUnitLimit((uint)BuyCuLimit))
            .AddInstruction(ComputeBudgetProgram.SetComputeUnitPrice(priorityFee));

        var ataInfo = await _rpc.GetAccountInfoAsync(userAta.Key);
        if (ataInfo.WasSuccessful && ataInfo.Result?.Value == null)
        {
            builder.AddInstruction(AssociatedTokenAccountProgram.CreateAssociatedTokenAccount(_trader, _trader, mintKey));
            Logging.Log.Dbg($"creating ata for {mint[..8]}");
        }

        builder.AddInstruction(PumpProgram.Buy(mintKey, curveAddr, assocCurve, userAta, _trader.PublicKey, tokensOut, maxSol));

        return await SendAsync(builder, $"buy {mint[..8]} tok={tokensOut / 1e6:0.##} maxSol={maxSol / 1e9:0.####}");
    }

    public async Task<(bool Ok, string? Error, string? Signature)> SellAsync(string mint, ulong tokens, int slippageBps, ulong priorityFee, bool closeAta)
    {
        var curve = await _curves.GetAsync(mint);
        if (curve == null)
            return (false, "curve not found", null);

        var mintKey = new PublicKey(mint);
        var solOut = CurveMath.QuoteSellSol(curve.VirtualSolReserves, curve.VirtualTokenReserves, tokens);
        var minSol = solOut > solOut * (ulong)slippageBps / 10000 ? solOut - solOut * (ulong)slippageBps / 10000 : 0;

        var curveAddr = PdaLookup.BondingCurve(mintKey);
        var assocCurve = PdaLookup.AssociatedBondingCurve(curveAddr, mintKey);
        var userAta = AssociatedTokenAccountProgram.DeriveAssociatedTokenAccount(_trader, mintKey);

        var builder = new TransactionBuilder()
            .SetFeePayer(_trader)
            .AddInstruction(ComputeBudgetProgram.SetComputeUnitLimit((uint)SellCuLimit))
            .AddInstruction(ComputeBudgetProgram.SetComputeUnitPrice(priorityFee))
            .AddInstruction(PumpProgram.Sell(mintKey, curveAddr, assocCurve, userAta, _trader.PublicKey, tokens, minSol));

        if (closeAta)
            builder.AddInstruction(TokenProgram.CloseAccount(userAta, _trader.PublicKey, _trader.PublicKey, TokenProgram.ProgramIdKey));

        return await SendAsync(builder, $"sell {mint[..8]} tok={tokens / 1e6:0.##} minSol={minSol / 1e9:0.####}");
    }

    private async Task<(bool Ok, string? Error, string? Signature)> SendAsync(TransactionBuilder builder, string what)
    {
        var bh = await _rpc.GetLatestBlockHashAsync();
        if (!bh.WasSuccessful || bh.Result?.Value == null)
            return (false, "no blockhash", null);

        byte[] tx;
        try
        {
            tx = builder.SetRecentBlockHash(bh.Result.Value.Blockhash).Build(_trader);
        }
        catch (Exception ex)
        {
            return (false, $"build: {ex.Message}", null);
        }

        var res = await _rpc.SendTransactionAsync(tx, skipPreflight: true);
        if (!res.WasSuccessful || string.IsNullOrEmpty(res.Result))
        {
            Logging.Log.Err($"{what}: send failed: {res.Reason} raw={res.RawRpcResponse}");
            return (false, res.Reason ?? "send failed", null);
        }

        Logging.Log.Info($"{what}: sent {res.Result}");
        _ = ConfirmAsync(res.Result, what);
        return (true, null, res.Result);
    }

    // poll status, ws confirmation would be nicer but this is enough
    private async Task ConfirmAsync(string signature, string what)
    {
        for (int i = 0; i < 6; i++)
        {
            await Task.Delay(2000);
            var st = await _rpc.CallAsync(cl => cl.GetSignatureStatusesAsync(new List<string> { signature }), "getSignatureStatuses");
            var info = st.Result?.Value?.FirstOrDefault();
            if (info == null) continue;
            if (info.Error != null)
            {
                Logging.Log.Warn($"{what}: tx {signature[..8]}... failed on chain: {info.Error}");
                return;
            }
            if (info.Confirmations == null || info.ConfirmationStatus == "finalized")
            {
                Logging.Log.Info($"{what}: confirmed {signature[..8]}...");
                return;
            }
        }
        Logging.Log.Dbg($"{what}: no confirmation seen for {signature[..8]}...");
    }
}
