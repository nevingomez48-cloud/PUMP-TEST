using System.Security.Cryptography;
using System.Text;
using Solnet.Rpc.Models;

namespace PumpCopy.Core.Pump;

public record LeaderTrade(
    string Signature,
    string Trader,
    string Mint,
    bool IsBuy,
    ulong SolAmount,
    ulong TokenAmount,
    ulong VirtualSolReserves,
    ulong VirtualTokenReserves,
    long Timestamp);

// pump.fun emits a Trade event through the event authority; it shows up in
// tx logs as "Program data: <base64>". that event carries exact fill amounts,
// unlike the instruction args which are only limits.
public static class TradeDecoder
{
    private static readonly byte[] TradeDisc = SHA256.HashData(Encoding.UTF8.GetBytes("event:Trade"))[..8];
    private const string Prefix = "Program data: ";

    public static List<LeaderTrade> Decode(TransactionMetaSlotInfo tx, string signature)
    {
        var result = new List<LeaderTrade>();
        if (tx.Meta?.LogMessages == null || tx.Meta.Error != null)
            return result;

        foreach (var line in tx.Meta.LogMessages)
        {
            if (line == null || !line.StartsWith(Prefix))
                continue;

            byte[] raw;
            try { raw = Convert.FromBase64String(line[Prefix.Length..].Trim()); }
            catch { continue; }

            var trade = ParseEvent(raw, signature);
            if (trade != null)
                result.Add(trade);
        }

        return result;
    }

    private static LeaderTrade? ParseEvent(byte[] raw, string signature)
    {
        // disc(8) mint(32) sol(8) tok(8) isBuy(1) user(32) ts(8) vsol(8) vtok(8)
        if (raw.Length < 105)
            return null;
        for (int i = 0; i < 8; i++)
            if (raw[i] != TradeDisc[i])
                return null;

        int o = 8;
        var mint = ReadPubkey(raw, ref o);
        var sol = ReadU64(raw, ref o);
        var tok = ReadU64(raw, ref o);
        var isBuy = raw[o++] != 0;
        var user = ReadPubkey(raw, ref o);
        var ts = (long)ReadU64(raw, ref o);
        var vsol = ReadU64(raw, ref o);
        var vtok = ReadU64(raw, ref o);

        return new LeaderTrade(signature, user, mint, isBuy, sol, tok, vsol, vtok, ts);
    }

    private static string ReadPubkey(byte[] b, ref int o)
    {
        var key = new Solnet.Wallet.PublicKey(b[o..(o + 32)]);
        o += 32;
        return key.Key;
    }

    private static ulong ReadU64(byte[] b, ref int o)
    {
        ulong v = 0;
        for (int i = 7; i >= 0; i--)
            v = (v << 8) | b[o + i];
        o += 8;
        return v;
    }
}
