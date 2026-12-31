using System.Drawing;
using System.Drawing.Imaging;

namespace CryptoDataStore.Core;

public static class Stego
{
    public static void Hide(byte[] shareBytes, string carrierPath, string outputPath)
    {
        using var source = new Bitmap(carrierPath);
        using var bitmap = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.DrawImage(source, 0, 0, source.Width, source.Height);
        }

        var blob = BuildBlob(shareBytes);
        var bitsNeeded = blob.Length * 8;
        var capacity = bitmap.Width * bitmap.Height * 3;
        if (bitsNeeded > capacity)
        {
            throw new InvalidOperationException("Carrier PNG is too small for the share.");
        }

        var bitIndex = 0;
        for (var y = 0; y < bitmap.Height && bitIndex < bitsNeeded; y++)
        {
            for (var x = 0; x < bitmap.Width && bitIndex < bitsNeeded; x++)
            {
                var color = bitmap.GetPixel(x, y);
                var r = SetBit(color.R, blob, ref bitIndex, bitsNeeded);
                var g = SetBit(color.G, blob, ref bitIndex, bitsNeeded);
                var b = SetBit(color.B, blob, ref bitIndex, bitsNeeded);
                bitmap.SetPixel(x, y, Color.FromArgb(color.A, r, g, b));
            }
        }

        bitmap.Save(outputPath, ImageFormat.Png);
    }

    public static byte[] Find(string path)
    {
        using var bitmap = new Bitmap(path);
        var bits = new List<int>();
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var color = bitmap.GetPixel(x, y);
                bits.Add(color.R & 1);
                bits.Add(color.G & 1);
                bits.Add(color.B & 1);
            }
        }

        var header = ReadBytes(bits, 0, 8);
        if (header[0] != (byte)'C' || header[1] != (byte)'D' || header[2] != (byte)'S' || header[3] != (byte)'C')
        {
            throw new InvalidOperationException("Concealed share magic is invalid.");
        }

        var length = (header[4] << 24) | (header[5] << 16) | (header[6] << 8) | header[7];
        var share = ReadBytes(bits, 8, length);
        var hash = ReadBytes(bits, 8 + length, 32);
        if (!hash.SequenceEqual(BinaryUtil.Sha256(share)))
        {
            throw new InvalidOperationException("Concealed share checksum failed.");
        }

        return share;
    }

    private static byte[] BuildBlob(byte[] shareBytes)
    {
        var blob = new byte[8 + shareBytes.Length + 32];
        blob[0] = (byte)'C';
        blob[1] = (byte)'D';
        blob[2] = (byte)'S';
        blob[3] = (byte)'C';
        blob[4] = (byte)(shareBytes.Length >> 24);
        blob[5] = (byte)(shareBytes.Length >> 16);
        blob[6] = (byte)(shareBytes.Length >> 8);
        blob[7] = (byte)shareBytes.Length;
        Buffer.BlockCopy(shareBytes, 0, blob, 8, shareBytes.Length);
        Buffer.BlockCopy(BinaryUtil.Sha256(shareBytes), 0, blob, 8 + shareBytes.Length, 32);
        return blob;
    }

    private static int SetBit(int channel, byte[] blob, ref int bitIndex, int bitsNeeded)
    {
        if (bitIndex >= bitsNeeded)
        {
            return channel;
        }

        var bit = (blob[bitIndex / 8] >> (7 - (bitIndex % 8))) & 1;
        bitIndex++;
        return (channel & 0xFE) | bit;
    }

    private static byte[] ReadBytes(List<int> bits, int offset, int length)
    {
        var output = new byte[length];
        for (var i = 0; i < length; i++)
        {
            byte value = 0;
            for (var bit = 0; bit < 8; bit++)
            {
                var index = (offset + i) * 8 + bit;
                if (index >= bits.Count)
                {
                    throw new InvalidOperationException("Concealed share is truncated.");
                }

                value = (byte)((value << 1) | bits[index]);
            }

            output[i] = value;
        }

        return output;
    }
}
