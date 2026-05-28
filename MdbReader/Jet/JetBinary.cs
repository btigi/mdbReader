namespace MdbReader.Jet;

internal static class JetBinary
{
    public static byte GetByte(ReadOnlySpan<byte> buffer, int offset) => buffer[offset];

    public static ushort GetUInt16(ReadOnlySpan<byte> buffer, int offset) => (ushort)(buffer[offset] | (buffer[offset + 1] << 8));

    public static int GetInt32(ReadOnlySpan<byte> buffer, int offset) => buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24);

    public static float GetSingle(ReadOnlySpan<byte> buffer, int offset)
    {
        var bits = (uint)GetInt32(buffer, offset);
        return BitConverter.UInt32BitsToSingle(bits);
    }

    public static double GetDouble(ReadOnlySpan<byte> buffer, int offset)
    {
        var bits = (ulong)(uint)GetInt32(buffer, offset) | ((ulong)(uint)GetInt32(buffer, offset + 4) << 32);
        return BitConverter.UInt64BitsToDouble(bits);
    }
}