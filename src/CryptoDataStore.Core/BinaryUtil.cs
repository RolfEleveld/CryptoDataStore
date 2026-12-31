using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace CryptoDataStore.Core;

internal static class BinaryUtil
{
    public static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        RandomNumberGenerator.Fill(bytes);
        return bytes;
    }

    public static string ToHex(byte[] data) => Convert.ToHexString(data).ToLowerInvariant();

    public static byte[] FromHex(string hex) => Convert.FromHexString(hex);

    public static byte[] Sha256(byte[] data) => SHA256.HashData(data);

    public static byte[] Md5(byte[] data) => MD5.HashData(data);

    public static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                var mask = (uint)-(int)(crc & 1);
                crc = (crc >> 1) ^ (0xEDB88320u & mask);
            }
        }

        return ~crc;
    }

    public static void WriteU16Be(Stream stream, ushort value)
    {
        Span<byte> buffer = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(buffer, value);
        stream.Write(buffer);
    }

    public static void WriteU32Be(Stream stream, uint value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(buffer, value);
        stream.Write(buffer);
    }

    public static void WriteU64Be(Stream stream, ulong value)
    {
        Span<byte> buffer = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(buffer, value);
        stream.Write(buffer);
    }

    public static ushort ReadU16Be(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadUInt16BigEndian(data);

    public static uint ReadU32Be(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadUInt32BigEndian(data);

    public static ulong ReadU64Be(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadUInt64BigEndian(data);

    public static void WriteU16Le(Stream stream, ushort value)
    {
        Span<byte> buffer = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(buffer, value);
        stream.Write(buffer);
    }

    public static void WriteU32Le(Stream stream, uint value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(buffer, value);
        stream.Write(buffer);
    }

    public static void WriteU64Le(Stream stream, ulong value)
    {
        Span<byte> buffer = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(buffer, value);
        stream.Write(buffer);
    }

    public static byte[] Xor(byte[] left, byte[] right)
    {
        if (left.Length != right.Length)
        {
            throw new InvalidOperationException("XOR inputs must have the same length.");
        }

        var output = new byte[left.Length];
        for (var i = 0; i < left.Length; i++)
        {
            output[i] = (byte)(left[i] ^ right[i]);
        }

        return output;
    }

    public static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value);
}
