using System.Text;

namespace CryptoDataStore.Core;

public sealed class KeyShareFile
{
    public required byte[] Bytes { get; init; }
    public required byte[] ContainerId { get; init; }
    public required bool PasswordMode { get; init; }
    public required bool DocumentBound { get; init; }
    public required byte Threshold { get; init; }
    public required byte Count { get; init; }
    public required byte Index { get; init; }
    public required byte[] Payload { get; init; }
}

public static class KeyShare
{
    public static KeyShareFile Create(byte[] containerId, bool passwordMode, bool documentBound, byte threshold, byte count, byte index, byte[] payload)
    {
        using var stream = new MemoryStream();
        stream.Write("CDSK"u8);
        BinaryUtil.WriteU16Be(stream, 1);
        BinaryUtil.WriteU16Be(stream, 1);
        var flags = (ushort)((passwordMode ? 1 : 0) | (documentBound ? 2 : 0));
        BinaryUtil.WriteU16Be(stream, flags);
        stream.Write(containerId);
        BinaryUtil.WriteU16Be(stream, 1);
        stream.WriteByte(threshold);
        stream.WriteByte(count);
        stream.WriteByte(index);
        BinaryUtil.WriteU16Be(stream, (ushort)payload.Length);
        stream.Write(payload);
        var body = stream.ToArray();
        stream.Write(BinaryUtil.Sha256(body));
        return Parse(stream.ToArray());
    }

    public static KeyShareFile Parse(byte[] bytes)
    {
        if (bytes.Length < 65 || Encoding.ASCII.GetString(bytes, 0, 4) != "CDSK")
        {
            throw new InvalidOperationException("Key share magic is invalid.");
        }

        var version = BinaryUtil.ReadU16Be(bytes.AsSpan(4, 2));
        var algorithm = BinaryUtil.ReadU16Be(bytes.AsSpan(6, 2));
        var flags = BinaryUtil.ReadU16Be(bytes.AsSpan(8, 2));
        var scheme = BinaryUtil.ReadU16Be(bytes.AsSpan(26, 2));
        if (version != 1 || algorithm != 1 || scheme != 1 || (flags & ~0x3) != 0)
        {
            throw new InvalidOperationException("Key share format is unsupported.");
        }

        var payloadLen = BinaryUtil.ReadU16Be(bytes.AsSpan(31, 2));
        if (bytes.Length != 33 + payloadLen + 32)
        {
            throw new InvalidOperationException("Key share length is invalid.");
        }

        var checksum = bytes.AsSpan(33 + payloadLen, 32).ToArray();
        var actual = BinaryUtil.Sha256(bytes.AsSpan(0, 33 + payloadLen).ToArray());
        if (!checksum.SequenceEqual(actual))
        {
            throw new InvalidOperationException("Key share checksum failed.");
        }

        return new KeyShareFile
        {
            Bytes = bytes,
            ContainerId = bytes.AsSpan(10, 16).ToArray(),
            PasswordMode = (flags & 1) != 0,
            DocumentBound = (flags & 2) != 0,
            Threshold = bytes[28],
            Count = bytes[29],
            Index = bytes[30],
            Payload = bytes.AsSpan(33, payloadLen).ToArray()
        };
    }

    public static string FileName(byte[] containerId, byte index) =>
        $"{BinaryUtil.ToHex(containerId)}.s{index:D3}.cdskey";

    public static string QrFileName(byte[] containerId, byte index) =>
        $"{BinaryUtil.ToHex(containerId)}.s{index:D3}.png";
}
