namespace CryptoDataStore.Core;

public sealed class DataVolume
{
    public required string Name { get; init; }
    public required long Offset { get; init; }
    public required byte[] Bytes { get; init; }
}

public static class Volumes
{
    public static IReadOnlyList<DataVolume> Split(byte[] sealedBytes, byte[] containerId, int count)
    {
        if (count < 2)
        {
            throw new InvalidOperationException("At least two data volumes are required.");
        }

        var volumes = new List<DataVolume>();
        var baseSize = sealedBytes.Length / count;
        var remainder = sealedBytes.Length % count;
        var offset = 0;
        for (var i = 0; i < count; i++)
        {
            var length = baseSize + (i < remainder ? 1 : 0);
            var bytes = sealedBytes.AsSpan(offset, length).ToArray();
            volumes.Add(new DataVolume
            {
                Name = $"{BinaryUtil.ToHex(containerId)}.d{(i + 1):D4}",
                Offset = offset,
                Bytes = bytes
            });
            offset += length;
        }

        return volumes;
    }

    public static byte[] Join(IReadOnlyList<DataVolume> volumes, int sealedLength)
    {
        var ordered = volumes.OrderBy(volume => volume.Offset).ToList();
        using var stream = new MemoryStream();
        foreach (var volume in ordered)
        {
            stream.Write(volume.Bytes);
        }

        var joined = stream.ToArray();
        if (joined.Length != sealedLength)
        {
            throw new InvalidOperationException("Joined volumes do not match the sealed length.");
        }

        return joined;
    }
}
