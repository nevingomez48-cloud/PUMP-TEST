using System.Numerics;

namespace PumpCopy.Core.Pump;

// constant-product quotes for the pump.fun bonding curve.
// solnet.pumpfun did spot-price math here which ignored slippage completely,
// these are the real formulas from the program: out = v_out * in_eff / (v_in + in_eff)
public static class CurveMath
{
    public const int FeeBps = 100; // 1%

    public static ulong QuoteBuyTokens(ulong virtualSol, ulong virtualTok, ulong solInLamports)
    {
        if (virtualSol == 0 || virtualTok == 0 || solInLamports == 0)
            return 0;
        ulong eff = solInLamports - solInLamports * FeeBps / 10000;
        return (ulong)(new BigInteger(virtualTok) * eff / (virtualSol + eff));
    }

    public static ulong QuoteSellSol(ulong virtualSol, ulong virtualTok, ulong tokensIn)
    {
        if (virtualSol == 0 || virtualTok == 0 || tokensIn == 0)
            return 0;
        ulong eff = tokensIn - tokensIn * FeeBps / 10000;
        return (ulong)(new BigInteger(virtualSol) * eff / (virtualTok + eff));
    }

    // spot price in SOL per whole token (tokens have 6 decimals)
    public static decimal SpotPriceSol(ulong virtualSol, ulong virtualTok)
    {
        if (virtualTok == 0) return 0m;
        return (virtualSol / (decimal)virtualTok) * 1_000_000m;
    }

    public static (ulong VirtualSol, ulong VirtualTok) AfterBuy(ulong virtualSol, ulong virtualTok, ulong solInLamports, ulong tokensOut)
    {
        ulong eff = solInLamports - solInLamports * FeeBps / 10000;
        return (virtualSol + eff, virtualTok - tokensOut);
    }

    public static (ulong VirtualSol, ulong VirtualTok) AfterSell(ulong virtualSol, ulong virtualTok, ulong solOut, ulong tokensIn)
    {
        ulong eff = tokensIn - tokensIn * FeeBps / 10000;
        return (virtualSol - solOut, virtualTok + eff);
    }
}
