using System.Security.Cryptography;
using System.Text;
using PumpCopy.Core.Pump;
using Solnet.Rpc.Models;
using Solnet.Wallet;

namespace PumpCopy.Core.Tests;

public class TradeDecoderTests
{
    private static byte[] BuildEvent(PublicKey mint, PublicKey user, ulong sol, ulong tok, bool isBuy)
    {
        var disc = SHA256.HashData(Encoding.UTF8.GetBytes("event:Trade"))[..8];
        var buf = new List<byte>();
        buf.AddRange(disc);
        buf.AddRange(mint.KeyBytes);
        buf.AddRange(LE(sol));
        buf.AddRange(LE(tok));
        buf.Add((byte)(isBuy ? 1 : 0));
        buf.AddRange(user.KeyBytes);
        buf.AddRange(LE(1700000000));
        buf.AddRange(LE(31_000_000_000));
        buf.AddRange(LE(1_070_000_000_000_000));
        return buf.ToArray();
    }

    private static byte[] LE(ulong v)
    {
        var b = new byte[8];
        for (int i = 0; i < 8; i++) b[i] = (byte)(v >> (8 * i));
        return b;
    }

    private static TransactionMetaSlotInfo TxWithLogs(params string[] logs)
    {
        return new TransactionMetaSlotInfo
        {
            Meta = new TransactionMeta { LogMessages = logs },
        };
    }

    [Fact]
    public void Decode_BuyEvent_FieldsParsed()
    {
        var mint = new PublicKey(new byte[32]);
        var user = new PublicKey(Enumerable.Repeat((byte)7, 32).ToArray());
        var ev = BuildEvent(mint, user, 2_500_000_000, 81_000_000_000, true);

        var tx = TxWithLogs(
            "Program log: Instruction: Buy",
            "Program data: " + Convert.ToBase64String(ev),
            "Program log: filled");

        var trades = TradeDecoder.Decode(tx, "5Sig11111111111111111111111111111111111111111111111111");

        var t = Assert.Single(trades);
        Assert.True(t.IsBuy);
        Assert.Equal(2_500_000_000UL, t.SolAmount);
        Assert.Equal(81_000_000_000UL, t.TokenAmount);
        Assert.Equal(user.Key, t.Trader);
        Assert.Equal(mint.Key, t.Mint);
        Assert.Equal(31_000_000_000UL, t.VirtualSolReserves);
        Assert.Equal(1700000000, t.Timestamp);
    }

    [Fact]
    public void Decode_ForeignEvent_Ignored()
    {
        var junk = SHA256.HashData(Encoding.UTF8.GetBytes("event:SomethingElse"))[..8]
            .Concat(new byte[120]).ToArray();
        var tx = TxWithLogs("Program data: " + Convert.ToBase64String(junk));

        Assert.Empty(TradeDecoder.Decode(tx, "sig2"));
    }

    [Fact]
    public void Decode_FailedTx_Skipped()
    {
        var mint = new PublicKey(new byte[32]);
        var user = new PublicKey(Enumerable.Repeat((byte)7, 32).ToArray());
        var ev = BuildEvent(mint, user, 1, 1, false);
        var tx = TxWithLogs("Program data: " + Convert.ToBase64String(ev));
        tx.Meta.Error = new TransactionError();

        Assert.Empty(TradeDecoder.Decode(tx, "sig3"));
    }
}
