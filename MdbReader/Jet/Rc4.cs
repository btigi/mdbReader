namespace MdbReader.Jet;

internal static class Rc4
{
    public static void TransformInPlace(ReadOnlySpan<byte> key, Span<byte> buffer)
    {
        Span<byte> state = stackalloc byte[256];
        for (var index = 0; index < 256; index++)
        {
            state[index] = (byte)index;
        }

        byte keyIndex = 0;
        byte stateIndex = 0;
        for (var counter = 0; counter < 256; counter++)
        {
            stateIndex = (byte)(key[keyIndex] + state[counter] + stateIndex);
            (state[counter], state[stateIndex]) = (state[stateIndex], state[counter]);
            keyIndex = (byte)((keyIndex + 1) % key.Length);
        }

        byte x = 0;
        byte y = 0;
        for (var counter = 0; counter < buffer.Length; counter++)
        {
            x = (byte)((x + 1) % 256);
            y = (byte)((state[x] + y) % 256);
            (state[x], state[y]) = (state[y], state[x]);
            var xorIndex = state[(state[x] + state[y]) % 256];
            buffer[counter] ^= xorIndex;
        }
    }
}