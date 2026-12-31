namespace CryptoDataStore.Core;

public sealed class CdsShare
{
    public required byte Index { get; init; }
    public required byte[] Payload { get; init; }
}

public static class Shamir
{
    private static readonly byte[] Exp = new byte[512];
    private static readonly byte[] Log = new byte[256];

    static Shamir()
    {
        byte x = 1;
        for (var i = 0; i < 255; i++)
        {
            Exp[i] = x;
            Log[x] = (byte)i;
            x = MultiplyUnreduced(x, 0x03);
        }

        for (var i = 255; i < 512; i++)
        {
            Exp[i] = Exp[i - 255];
        }
    }

    public static IReadOnlyList<CdsShare> Split(byte[] secret, int threshold, int count)
    {
        if (threshold < 1 || count < threshold || count > 255)
        {
            throw new InvalidOperationException("Share threshold and count are invalid.");
        }

        if (count == 1)
        {
            return [new CdsShare { Index = 1, Payload = secret.ToArray() }];
        }

        var shares = Enumerable.Range(1, count)
            .Select(i => new CdsShare { Index = (byte)i, Payload = new byte[secret.Length] })
            .ToArray();

        for (var offset = 0; offset < secret.Length; offset++)
        {
            var coefficients = new byte[threshold];
            coefficients[0] = secret[offset];
            for (var i = 1; i < threshold; i++)
            {
                coefficients[i] = BinaryUtil.RandomBytes(1)[0];
            }

            foreach (var share in shares)
            {
                share.Payload[offset] = Evaluate(coefficients, share.Index);
            }
        }

        return shares;
    }

    public static byte[] Combine(IReadOnlyList<CdsShare> shares)
    {
        if (shares.Count == 0)
        {
            throw new InvalidOperationException("No shares were provided.");
        }

        var length = shares[0].Payload.Length;
        if (shares.Any(share => share.Payload.Length != length))
        {
            throw new InvalidOperationException("Share lengths do not match.");
        }

        if (shares.Select(share => share.Index).Distinct().Count() != shares.Count)
        {
            throw new InvalidOperationException("Duplicate share indexes are not allowed.");
        }

        if (shares.Count == 1 && shares[0].Index == 1)
        {
            return shares[0].Payload.ToArray();
        }

        var secret = new byte[length];
        for (var offset = 0; offset < length; offset++)
        {
            secret[offset] = Interpolate(shares, offset);
        }

        return secret;
    }

    private static byte Evaluate(byte[] coefficients, byte x)
    {
        byte result = 0;
        for (var i = coefficients.Length - 1; i >= 0; i--)
        {
            result = (byte)(Multiply(result, x) ^ coefficients[i]);
        }

        return result;
    }

    private static byte Interpolate(IReadOnlyList<CdsShare> shares, int offset)
    {
        byte secret = 0;
        for (var i = 0; i < shares.Count; i++)
        {
            byte numerator = 1;
            byte denominator = 1;
            for (var j = 0; j < shares.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                numerator = Multiply(numerator, shares[j].Index);
                denominator = Multiply(denominator, (byte)(shares[i].Index ^ shares[j].Index));
            }

            var lagrange = Multiply(shares[i].Payload[offset], Divide(numerator, denominator));
            secret ^= lagrange;
        }

        return secret;
    }

    private static byte Multiply(byte a, byte b)
    {
        if (a == 0 || b == 0)
        {
            return 0;
        }

        return Exp[Log[a] + Log[b]];
    }

    private static byte Divide(byte a, byte b)
    {
        if (b == 0)
        {
            throw new InvalidOperationException("Cannot divide by zero in GF(256).");
        }

        if (a == 0)
        {
            return 0;
        }

        return Exp[Log[a] + 255 - Log[b]];
    }

    private static byte MultiplyUnreduced(byte a, byte b)
    {
        byte result = 0;
        for (var i = 0; i < 8; i++)
        {
            if ((b & 1) != 0)
            {
                result ^= a;
            }

            var high = (a & 0x80) != 0;
            a <<= 1;
            if (high)
            {
                a ^= 0x1B;
            }

            b >>= 1;
        }

        return result;
    }
}
