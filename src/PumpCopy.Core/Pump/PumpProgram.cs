using Solnet.Programs;
using Solnet.Rpc.Models;
using Solnet.Wallet;

namespace PumpCopy.Core.Pump;

public static class PumpAddresses
{
    public static readonly PublicKey Program = new("6EF8rrecthR5Dkzon8Nwu78hRvfCKubJ14M5uBEwF6P");
    public static readonly PublicKey FeeReceiver = new("CebN5WGQ4jvEPvsVU4EoHEpgzq1VV7AbicfhtW4xC9iM");
    public static readonly PublicKey Global = new("4wTV1YmiEkRvAtNtsSGPtUrqRYQMe5SKy2uB4Jjaxnjf");
    public static readonly PublicKey EventAuthority = new("Ce6TQqeHC9p8KetsN6JsjHK7UTZk7nasjjnr7XxXp9F1");
}

// instruction layouts ported from Solnet.Pumpfun (Bifrost), discriminators
// match the pump.fun IDL: sha256("global:buy")[..8], sha256("global:sell")[..8]
public static class PumpProgram
{
    public static readonly byte[] BuyDiscriminator = { 0x66, 0x06, 0x3d, 0x12, 0x01, 0xda, 0xeb, 0xea };
    public static readonly byte[] SellDiscriminator = { 0x33, 0xe6, 0x85, 0xa4, 0x01, 0x7f, 0x83, 0xad };

    public static TransactionInstruction Buy(
        PublicKey mint,
        PublicKey bondingCurve,
        PublicKey associatedBondingCurve,
        PublicKey userAta,
        PublicKey user,
        ulong tokenOut,
        ulong maxSolIn)
    {
        List<AccountMeta> keys = new()
        {
            AccountMeta.ReadOnly(PumpAddresses.Global, false),
            AccountMeta.Writable(PumpAddresses.FeeReceiver, false),
            AccountMeta.ReadOnly(mint, false),
            AccountMeta.Writable(bondingCurve, false),
            AccountMeta.Writable(associatedBondingCurve, false),
            AccountMeta.Writable(userAta, false),
            AccountMeta.Writable(user, true),
            AccountMeta.ReadOnly(SystemProgram.ProgramIdKey, false),
            AccountMeta.ReadOnly(TokenProgram.ProgramIdKey, false),
            AccountMeta.ReadOnly(SysVars.RentKey, false),
            AccountMeta.ReadOnly(PumpAddresses.EventAuthority, false),
            AccountMeta.ReadOnly(PumpAddresses.Program, false),
        };

        byte[] data = new byte[24];
        BuyDiscriminator.CopyTo(data, 0);
        WriteU64(data, 8, tokenOut);
        WriteU64(data, 16, maxSolIn);

        return new TransactionInstruction { Keys = keys, ProgramId = PumpAddresses.Program, Data = data };
    }

    public static TransactionInstruction Sell(
        PublicKey mint,
        PublicKey bondingCurve,
        PublicKey associatedBondingCurve,
        PublicKey userAta,
        PublicKey user,
        ulong tokenOut,
        ulong minSolOut)
    {
        List<AccountMeta> keys = new()
        {
            AccountMeta.ReadOnly(PumpAddresses.Global, false),
            AccountMeta.Writable(PumpAddresses.FeeReceiver, false),
            AccountMeta.ReadOnly(mint, false),
            AccountMeta.Writable(bondingCurve, false),
            AccountMeta.Writable(associatedBondingCurve, false),
            AccountMeta.Writable(userAta, false),
            AccountMeta.Writable(user, true),
            AccountMeta.ReadOnly(SystemProgram.ProgramIdKey, false),
            AccountMeta.ReadOnly(AssociatedTokenAccountProgram.ProgramIdKey, false),
            AccountMeta.ReadOnly(TokenProgram.ProgramIdKey, false),
            AccountMeta.ReadOnly(PumpAddresses.EventAuthority, false),
            AccountMeta.ReadOnly(PumpAddresses.Program, false),
        };

        byte[] data = new byte[24];
        SellDiscriminator.CopyTo(data, 0);
        WriteU64(data, 8, tokenOut);
        WriteU64(data, 16, minSolOut);

        return new TransactionInstruction { Keys = keys, ProgramId = PumpAddresses.Program, Data = data };
    }

    internal static void WriteU64(byte[] dst, int offset, ulong value)
    {
        for (int i = 0; i < 8; i++)
            dst[offset + i] = (byte)(value >> (8 * i));
    }
}
