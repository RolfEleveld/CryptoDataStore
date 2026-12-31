using System.IO.Compression;
using System.Text;

namespace CryptoDataStore.Core;

public sealed class CdsFileEntry
{
    public required string Name { get; init; }
    public required byte[] Bytes { get; init; }
}

public static class Payload
{
    public static byte[] Pack(IReadOnlyList<CdsFileEntry> files, bool compress)
    {
        if (files.Count == 0)
        {
            throw new InvalidOperationException("Empty archives are rejected.");
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        using var stream = new MemoryStream();
        BinaryUtil.WriteU32Be(stream, (uint)files.Count);
        foreach (var file in files)
        {
            ValidateName(file.Name);
            if (!names.Add(file.Name))
            {
                throw new InvalidOperationException($"Duplicate archive name: {file.Name}");
            }

            var nameBytes = Encoding.UTF8.GetBytes(file.Name);
            if (nameBytes.Length is < 1 or > 1024)
            {
                throw new InvalidOperationException("Archive names must be 1 to 1024 UTF-8 bytes.");
            }

            BinaryUtil.WriteU16Be(stream, (ushort)nameBytes.Length);
            stream.Write(nameBytes);
            BinaryUtil.WriteU64Be(stream, (ulong)file.Bytes.Length);
            stream.Write(file.Bytes);
        }

        var packed = stream.ToArray();
        return compress ? Compress(packed) : packed;
    }

    public static IReadOnlyList<CdsFileEntry> Unpack(byte[] payload, bool compressed)
    {
        var data = compressed ? Decompress(payload) : payload;
        using var stream = new MemoryStream(data);
        var count = ReadU32(stream);
        if (count == 0)
        {
            throw new InvalidOperationException("Empty archives are rejected.");
        }

        var files = new List<CdsFileEntry>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            var nameLen = ReadU16(stream);
            var nameBytes = ReadExact(stream, nameLen);
            var name = Encoding.UTF8.GetString(nameBytes);
            ValidateName(name);
            if (!names.Add(name))
            {
                throw new InvalidOperationException($"Duplicate archive name: {name}");
            }

            var size = ReadU64(stream);
            if (size > int.MaxValue)
            {
                throw new InvalidOperationException("Archive file is too large.");
            }

            files.Add(new CdsFileEntry { Name = name, Bytes = ReadExact(stream, (int)size) });
        }

        if (stream.Position != stream.Length)
        {
            throw new InvalidOperationException("Archive has trailing bytes.");
        }

        return files;
    }

    public static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains('\\') || name.StartsWith('/') || name.Contains(':'))
        {
            throw new InvalidOperationException($"Illegal archive path: {name}");
        }

        foreach (var segment in name.Split('/'))
        {
            if (segment is "" or "." or "..")
            {
                throw new InvalidOperationException($"Illegal archive path: {name}");
            }
        }
    }

    private static byte[] Compress(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return output.ToArray();
    }

    private static byte[] Decompress(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }

    private static ushort ReadU16(Stream stream)
    {
        var buffer = ReadExact(stream, 2);
        return BinaryUtil.ReadU16Be(buffer);
    }

    private static uint ReadU32(Stream stream)
    {
        var buffer = ReadExact(stream, 4);
        return BinaryUtil.ReadU32Be(buffer);
    }

    private static ulong ReadU64(Stream stream)
    {
        var buffer = ReadExact(stream, 8);
        return BinaryUtil.ReadU64Be(buffer);
    }

    private static byte[] ReadExact(Stream stream, int length)
    {
        var buffer = new byte[length];
        var read = stream.Read(buffer);
        if (read != length)
        {
            throw new InvalidOperationException("Archive is truncated.");
        }

        return buffer;
    }
}
