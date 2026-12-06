using System.Text;

namespace EarShare.Core.Qr;

public sealed record QrMatrix(int Size, bool[,] Modules);

/// <summary>
/// Pure C# ISO/IEC 18004 QR Code matrix generator (Byte mode, Error Correction Level M, Versions 1..6)
/// so Listen Along can render scannable QR codes offline with zero extra NuGet dependencies.
/// </summary>
public static class QrCodeGenerator
{
    private record struct VersionSpec(int Version, int TotalCodewords, int EcCodewordsPerBlock, int NumBlocks);

    // Level M capacity & Reed-Solomon specs for QR versions 1..6 (single-group or uniform blocks).
    private static readonly VersionSpec[] Specs =
    [
        new(1, 26, 10, 1),  // 16 data bytes (14 byte payload)
        new(2, 44, 16, 1),  // 28 data bytes (26 byte payload)
        new(3, 70, 26, 1),  // 44 data bytes (42 byte payload)
        new(4, 100, 18, 2), // 64 data bytes (62 byte payload)
        new(5, 134, 24, 2), // 86 data bytes (84 byte payload)
        new(6, 172, 16, 4), // 108 data bytes (106 byte payload)
    ];

    private static readonly int[][] AlignmentLocations =
    [
        [],
        [6, 18],
        [6, 22],
        [6, 26],
        [6, 30],
        [6, 34]
    ];

    private static readonly byte[] GfExp = new byte[512];
    private static readonly byte[] GfLog = new byte[256];

    static QrCodeGenerator()
    {
        int x = 1;
        for (int i = 0; i < 255; i++)
        {
            GfExp[i] = (byte)x;
            GfLog[x] = (byte)i;
            x <<= 1;
            if ((x & 0x100) != 0)
            {
                x ^= 0x11D;
            }
        }
        for (int i = 255; i < 512; i++)
        {
            GfExp[i] = GfExp[i - 255];
        }
    }

    public static QrMatrix Encode(string text)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(text);
        VersionSpec spec = SelectVersion(utf8.Length);
        int dataCapacity = spec.TotalCodewords - spec.EcCodewordsPerBlock * spec.NumBlocks;

        byte[] dataCodewords = BuildDataCodewords(utf8, dataCapacity);
        byte[] finalStream = AddErrorCorrectionAndInterleave(dataCodewords, spec);

        int size = spec.Version * 4 + 17;
        bool[,] modules = new bool[size, size];
        bool[,] isFunction = new bool[size, size];

        DrawFunctionPatterns(spec.Version, size, modules, isFunction);
        DrawCodewords(finalStream, size, modules, isFunction);

        int bestMask = SelectBestMask(size, modules, isFunction);
        ApplyMask(bestMask, size, modules, isFunction);
        DrawFormatBits(bestMask, size, modules, isFunction);

        return new QrMatrix(size, modules);
    }

    private static VersionSpec SelectVersion(int byteLen)
    {
        foreach (VersionSpec spec in Specs)
        {
            int dataBytes = spec.TotalCodewords - spec.EcCodewordsPerBlock * spec.NumBlocks;
            // 4 bits mode + 8 bits length + 8*byteLen + 4 terminator bits <= dataBytes * 8
            int maxPayload = dataBytes - 2;
            if (byteLen <= maxPayload)
                return spec;
        }
        throw new ArgumentException($"QR payload too long ({byteLen} bytes, max 106).");
    }

    private static byte[] BuildDataCodewords(byte[] payload, int dataCapacity)
    {
        var bits = new List<bool>(dataCapacity * 8);
        AppendBits(0b0100, 4, bits); // Byte mode indicator
        AppendBits(payload.Length, 8, bits);
        foreach (byte b in payload)
        {
            AppendBits(b, 8, bits);
        }

        int targetBits = dataCapacity * 8;
        int terminator = Math.Min(4, targetBits - bits.Count);
        for (int i = 0; i < terminator; i++) bits.Add(false);
        while (bits.Count % 8 != 0) bits.Add(false);

        byte[] result = new byte[dataCapacity];
        int byteIdx = 0;
        for (int i = 0; i < bits.Count; i += 8)
        {
            byte val = 0;
            for (int b = 0; b < 8; b++)
            {
                if (bits[i + b]) val |= (byte)(1 << (7 - b));
            }
            result[byteIdx++] = val;
        }

        byte[] padBytes = [0xEC, 0x11];
        int padIdx = 0;
        while (byteIdx < dataCapacity)
        {
            result[byteIdx++] = padBytes[padIdx];
            padIdx ^= 1;
        }

        return result;
    }

    private static byte[] AddErrorCorrectionAndInterleave(byte[] data, VersionSpec spec)
    {
        int blockDataLen = data.Length / spec.NumBlocks;
        byte[] rsDivisor = ComputeRsGenerator(spec.EcCodewordsPerBlock);

        var dataBlocks = new byte[spec.NumBlocks][];
        var ecBlocks = new byte[spec.NumBlocks][];

        for (int b = 0; b < spec.NumBlocks; b++)
        {
            byte[] block = new byte[blockDataLen];
            Array.Copy(data, b * blockDataLen, block, 0, blockDataLen);
            dataBlocks[b] = block;
            ecBlocks[b] = ComputeRsRemainder(block, rsDivisor);
        }

        byte[] result = new byte[spec.TotalCodewords];
        int idx = 0;
        for (int i = 0; i < blockDataLen; i++)
        {
            for (int b = 0; b < spec.NumBlocks; b++)
                result[idx++] = dataBlocks[b][i];
        }
        for (int i = 0; i < spec.EcCodewordsPerBlock; i++)
        {
            for (int b = 0; b < spec.NumBlocks; b++)
                result[idx++] = ecBlocks[b][i];
        }
        return result;
    }

    private static byte[] ComputeRsGenerator(int degree)
    {
        byte[] result = new byte[degree];
        result[degree - 1] = 1;
        int root = 1;
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < degree; j++)
            {
                result[j] = GfMultiply(result[j], (byte)root);
                if (j + 1 < degree)
                    result[j] ^= result[j + 1];
            }
            root = GfMultiply((byte)root, 2);
        }
        return result;
    }

    private static byte[] ComputeRsRemainder(byte[] data, byte[] divisor)
    {
        byte[] result = new byte[divisor.Length];
        foreach (byte b in data)
        {
            byte factor = (byte)(b ^ result[0]);
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[^1] = 0;
            for (int i = 0; i < divisor.Length; i++)
                result[i] ^= GfMultiply(divisor[i], factor);
        }
        return result;
    }

    private static byte GfMultiply(byte a, byte b)
    {
        if (a == 0 || b == 0) return 0;
        return GfExp[GfLog[a] + GfLog[b]];
    }

    private static void DrawFunctionPatterns(int version, int size, bool[,] modules, bool[,] isFunction)
    {
        // Timing patterns
        for (int i = 0; i < size; i++)
        {
            SetFunctionModule(6, i, i % 2 == 0, modules, isFunction);
            SetFunctionModule(i, 6, i % 2 == 0, modules, isFunction);
        }

        // Finder patterns
        DrawFinderPattern(3, 3, size, modules, isFunction);
        DrawFinderPattern(size - 4, 3, size, modules, isFunction);
        DrawFinderPattern(3, size - 4, size, modules, isFunction);

        // Alignment patterns
        int[] align = AlignmentLocations[version - 1];
        for (int i = 0; i < align.Length; i++)
        {
            for (int j = 0; j < align.Length; j++)
            {
                if ((i == 0 && j == 0) || (i == 0 && j == align.Length - 1) || (i == align.Length - 1 && j == 0))
                    continue;
                DrawAlignmentPattern(align[i], align[j], modules, isFunction);
            }
        }

        // Reserve format info areas
        for (int i = 0; i <= 8; i++)
        {
            if (i != 6)
            {
                SetFunctionModule(8, i, false, modules, isFunction);
                SetFunctionModule(i, 8, false, modules, isFunction);
            }
        }
        for (int i = 0; i < 8; i++)
        {
            SetFunctionModule(size - 1 - i, 8, false, modules, isFunction);
            SetFunctionModule(8, size - 1 - i, false, modules, isFunction);
        }
        SetFunctionModule(8, size - 8, true, modules, isFunction); // Dark module
    }

    private static void DrawFinderPattern(int cx, int cy, int size, bool[,] modules, bool[,] isFunction)
    {
        for (int dy = -4; dy <= 4; dy++)
        {
            for (int dx = -4; dx <= 4; dx++)
            {
                int xx = cx + dx;
                int yy = cy + dy;
                if (xx < 0 || xx >= size || yy < 0 || yy >= size) continue;
                int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                bool dark = dist != 2 && dist != 4;
                SetFunctionModule(xx, yy, dark, modules, isFunction);
            }
        }
    }

    private static void DrawAlignmentPattern(int cx, int cy, bool[,] modules, bool[,] isFunction)
    {
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                bool dark = Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1;
                SetFunctionModule(cx + dx, cy + dy, dark, modules, isFunction);
            }
        }
    }

    private static void DrawCodewords(byte[] data, int size, bool[,] modules, bool[,] isFunction)
    {
        int bitIdx = 0;
        int totalBits = data.Length * 8;
        for (int right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int vert = 0; vert < size; vert++)
            {
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j;
                    bool upward = ((right + 1) & 2) == 0;
                    int y = upward ? size - 1 - vert : vert;
                    if (!isFunction[y, x] && bitIdx < totalBits)
                    {
                        modules[y, x] = ((data[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
                        bitIdx++;
                    }
                }
            }
        }
    }

    private static int SelectBestMask(int size, bool[,] modules, bool[,] isFunction)
    {
        int bestMask = 0;
        int bestPenalty = int.MaxValue;
        for (int mask = 0; mask < 8; mask++)
        {
            ApplyMask(mask, size, modules, isFunction);
            DrawFormatBits(mask, size, modules, isFunction);
            int penalty = ComputePenalty(size, modules);
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestMask = mask;
            }
            ApplyMask(mask, size, modules, isFunction); // Unmask
        }
        return bestMask;
    }

    private static void ApplyMask(int mask, int size, bool[,] modules, bool[,] isFunction)
    {
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (isFunction[y, x]) continue;
                bool invert = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    7 => ((x + y) % 2 + x * y % 3) % 2 == 0,
                    _ => false
                };
                if (invert) modules[y, x] = !modules[y, x];
            }
        }
    }

    private static void DrawFormatBits(int mask, int size, bool[,] modules, bool[,] isFunction)
    {
        // Level M indicator = 00
        int data = (0b00 << 3) | mask;
        int rem = data;
        for (int i = 0; i < 10; i++)
            rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
        int bits = ((data << 10) | rem) ^ 0x5412;

        for (int i = 0; i <= 5; i++) SetFunctionModule(8, i, ((bits >> i) & 1) != 0, modules, isFunction);
        SetFunctionModule(8, 7, ((bits >> 6) & 1) != 0, modules, isFunction);
        SetFunctionModule(8, 8, ((bits >> 7) & 1) != 0, modules, isFunction);
        SetFunctionModule(7, 8, ((bits >> 8) & 1) != 0, modules, isFunction);
        for (int i = 9; i < 15; i++) SetFunctionModule(14 - i, 8, ((bits >> i) & 1) != 0, modules, isFunction);

        for (int i = 0; i < 8; i++) SetFunctionModule(size - 1 - i, 8, ((bits >> i) & 1) != 0, modules, isFunction);
        for (int i = 8; i < 15; i++) SetFunctionModule(8, size - 15 + i, ((bits >> i) & 1) != 0, modules, isFunction);
    }

    private static int ComputePenalty(int size, bool[,] modules)
    {
        int penalty = 0;
        for (int y = 0; y < size; y++)
        {
            int run = 1;
            for (int x = 1; x < size; x++)
            {
                if (modules[y, x] == modules[y, x - 1])
                {
                    run++;
                    if (run == 5) penalty += 3;
                    else if (run > 5) penalty += 1;
                }
                else run = 1;
            }
        }
        for (int x = 0; x < size; x++)
        {
            int run = 1;
            for (int y = 1; y < size; y++)
            {
                if (modules[y, x] == modules[y - 1, x])
                {
                    run++;
                    if (run == 5) penalty += 3;
                    else if (run > 5) penalty += 1;
                }
                else run = 1;
            }
        }
        return penalty;
    }

    private static void SetFunctionModule(int x, int y, bool dark, bool[,] modules, bool[,] isFunction)
    {
        modules[y, x] = dark;
        isFunction[y, x] = true;
    }

    private static void AppendBits(int value, int bitCount, List<bool> dest)
    {
        for (int i = bitCount - 1; i >= 0; i--)
        {
            dest.Add(((value >> i) & 1) != 0);
        }
    }
}
