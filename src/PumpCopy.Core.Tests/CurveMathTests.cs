using PumpCopy.Core.Pump;

namespace PumpCopy.Core.Tests;

public class CurveMathTests
{
    // pump.fun launch state: 30 SOL virtual, 1.073e9 tokens virtual
    private const ulong VSol = 30_000_000_000;
    private const ulong VTok = 1_073_000_000_000_000;

    [Fact]
    public void Buy_OneSol_OnFreshCurve()
    {
        var tokens = CurveMath.QuoteBuyTokens(VSol, VTok, 1_000_000_000);

        // community-known ballpark: ~34.3m tokens for the first 1 SOL
        Assert.InRange(tokens, 34_000_000_000_000UL, 34_600_000_000_000UL);
    }

    [Fact]
    public void BuySell_RoundTrip_LosesAboutTwoPercent()
    {
        ulong solIn = 1_000_000_000;
        var tokens = CurveMath.QuoteBuyTokens(VSol, VTok, solIn);
        var (vSol2, vTok2) = CurveMath.AfterBuy(VSol, VTok, solIn, tokens);

        var solOut = CurveMath.QuoteSellSol(vSol2, vTok2, tokens);

        Assert.True(solOut < solIn);
        Assert.True(solOut > solIn * 97 / 100, $"round trip lost too much: {solOut}");
    }

    [Fact]
    public void BiggerBuy_WorsePrice()
    {
        var small = CurveMath.QuoteBuyTokens(VSol, VTok, 100_000_000);
        var big = CurveMath.QuoteBuyTokens(VSol, VTok, 1_000_000_000);

        // 10x sol must buy less than 10x tokens because of the curve
        Assert.True(big < small * 10);
    }

    [Fact]
    public void ZeroReserves_ReturnZero()
    {
        Assert.Equal(0UL, CurveMath.QuoteBuyTokens(0, VTok, 1_000_000_000));
        Assert.Equal(0UL, CurveMath.QuoteSellSol(VSol, 0, 1_000_000));
        Assert.Equal(0UL, CurveMath.QuoteBuyTokens(VSol, VTok, 0));
    }

    [Fact]
    public void BondingCurve_Deserialize_Layout()
    {
        var data = new byte[49];
        WriteU64(data, 8, 111);
        WriteU64(data, 16, 222);
        WriteU64(data, 24, 333);
        WriteU64(data, 32, 444);
        WriteU64(data, 40, 555);
        data[48] = 1;

        var c = BondingCurveAccount.Deserialize(data);

        Assert.NotNull(c);
        Assert.Equal(111UL, c.VirtualTokenReserves);
        Assert.Equal(222UL, c.VirtualSolReserves);
        Assert.Equal(333UL, c.RealTokenReserves);
        Assert.Equal(444UL, c.RealSolReserves);
        Assert.Equal(555UL, c.TokenTotalSupply);
        Assert.True(c.Complete);
    }

    private static void WriteU64(byte[] dst, int offset, ulong value)
    {
        for (int i = 0; i < 8; i++)
            dst[offset + i] = (byte)(value >> (8 * i));
    }
}
