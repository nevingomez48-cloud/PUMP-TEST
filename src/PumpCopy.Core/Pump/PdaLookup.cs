using System.Text;
using Solnet.Programs;
using Solnet.Wallet;

namespace PumpCopy.Core.Pump;

public static class PdaLookup
{
    public static PublicKey BondingCurve(PublicKey mint)
    {
        PublicKey.TryFindProgramAddress(
            new List<byte[]> { Encoding.UTF8.GetBytes("bonding-curve"), mint.KeyBytes },
            PumpAddresses.Program,
            out PublicKey curve,
            out _);
        return curve;
    }

    public static PublicKey AssociatedBondingCurve(PublicKey bondingCurve, PublicKey mint)
    {
        PublicKey.TryFindProgramAddress(
            new List<byte[]> { bondingCurve.KeyBytes, TokenProgram.ProgramIdKey.KeyBytes, mint.KeyBytes },
            AssociatedTokenAccountProgram.ProgramIdKey,
            out PublicKey ata,
            out _);
        return ata;
    }
}
