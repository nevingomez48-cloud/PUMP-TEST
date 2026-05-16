namespace PumpCopy.Core.Pump;

public class BondingCurveAccount
{
    public ulong VirtualTokenReserves { get; init; }
    public ulong VirtualSolReserves { get; init; }
    public ulong RealTokenReserves { get; init; }
    public ulong RealSolReserves { get; init; }
    public ulong TokenTotalSupply { get; init; }
    public bool Complete { get; init; }

    public static BondingCurveAccount? Deserialize(byte[] data)
    {
        // 8 byte discriminator then fixed layout
        if (data.Length < 49)
            return null;

        return new BondingCurveAccount
        {
            VirtualTokenReserves = ReadU64(data, 8),
            VirtualSolReserves = ReadU64(data, 16),
            RealTokenReserves = ReadU64(data, 24),
            RealSolReserves = ReadU64(data, 32),
            TokenTotalSupply = ReadU64(data, 40),
            Complete = data[48] != 0,
        };
    }

    private static ulong ReadU64(byte[] b, int o)
    {
        ulong v = 0;
        for (int i = 7; i >= 0; i--)
            v = (v << 8) | b[o + i];
        return v;
    }
}
