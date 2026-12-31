using System.Buffers.Binary;
using System.Text;

namespace CryptoDataStore.Core;

public sealed class RecoveryFile
{
    public required string Name { get; init; }
    public required byte[] Bytes { get; init; }
}

public static class Par2
{
    private static readonly byte[] Magic = "PAR2\0PKT"u8.ToArray();
    private static readonly Gf16 Field = new();

    public static IReadOnlyList<RecoveryFile> Create(string directory, IReadOnlyList<DataVolume> volumes, int surviveLossCount)
    {
        var files = volumes.Select(volume => new InputFile(volume.Name, volume.Bytes)).OrderBy(file => file.FileId, ByteArrayComparer.Instance).ToList();
        var sliceSize = ChooseSliceSize(files);
        var slices = BuildSlices(files, sliceSize);
        var largestVolumeSlices = files.Max(file => SliceCount(file.Bytes.Length, sliceSize));
        var recoveryCount = Math.Max(1, largestVolumeSlices * Math.Max(1, surviveLossCount));
        var recoverySetId = ComputeRecoverySetId(sliceSize, files);

        var indexPackets = new List<byte[]>();
        indexPackets.Add(CreateMainPacket(recoverySetId, sliceSize, files));
        foreach (var file in files)
        {
            indexPackets.Add(CreateFileDescriptionPacket(recoverySetId, file));
            indexPackets.Add(CreateIfscPacket(recoverySetId, file, sliceSize));
        }

        indexPackets.Add(CreateCreatorPacket(recoverySetId));

        var recoverySlices = new List<byte[]>();
        for (var exponent = 0; exponent < recoveryCount; exponent++)
        {
            recoverySlices.Add(CreateRecoveryPacket(recoverySetId, (uint)exponent, slices, sliceSize));
        }

        var volumeName = volumes[0].Name;
        var prefix = volumeName[..volumeName.IndexOf('.')];
        var indexName = $"{prefix}.par2";
        var indexBytes = Concat(indexPackets);
        File.WriteAllBytes(Path.Combine(directory, indexName), indexBytes);

        var width = Math.Max(2, (recoveryCount - 1).ToString().Length);
        var recoveryName = $"{prefix}.vol{0.ToString($"D{width}")}-{(recoveryCount - 1).ToString($"D{width}")}.par2";
        var recoveryBytes = Concat(indexPackets.Concat(recoverySlices));
        File.WriteAllBytes(Path.Combine(directory, recoveryName), recoveryBytes);

        return
        [
            new RecoveryFile { Name = indexName, Bytes = indexBytes },
            new RecoveryFile { Name = recoveryName, Bytes = recoveryBytes }
        ];
    }

    public static IReadOnlyList<DataVolume> Repair(string directory, IReadOnlyList<string> volumeNames, IReadOnlyList<string> recoveryNames)
    {
        var packets = recoveryNames.SelectMany(name => ReadPackets(File.ReadAllBytes(Path.Combine(directory, name)))).ToList();
        var main = packets.First(packet => packet.Type == "PAR 2.0\0Main\0\0\0\0");
        var sliceSize = (int)BinaryPrimitives.ReadUInt64LittleEndian(main.Body.AsSpan(0, 8));
        var fileCount = (int)BinaryPrimitives.ReadUInt32LittleEndian(main.Body.AsSpan(8, 4));
        var fileIds = Enumerable.Range(0, fileCount).Select(i => main.Body.AsSpan(12 + (i * 16), 16).ToArray()).ToList();

        var descriptions = packets.Where(packet => packet.Type == "PAR 2.0\0FileDesc")
            .Select(ParseDescription)
            .GroupBy(item => BinaryUtil.ToHex(item.FileId))
            .ToDictionary(group => group.Key, group => group.First());

        var volumes = new List<DataVolume>();
        long offset = 0;
        var missing = new List<(int SliceIndex, InputFile File, int LocalSlice)>();
        var presentSlices = new Dictionary<int, byte[]>();
        var sliceIndex = 0;

        foreach (var fileId in fileIds)
        {
            var description = descriptions[BinaryUtil.ToHex(fileId)];
            var path = Path.Combine(directory, description.Name);
            byte[]? bytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var intact = bytes != null && BinaryUtil.Md5(bytes).SequenceEqual(description.HashFull) && bytes.Length == description.Length;
            var file = new InputFile(description.Name, intact ? bytes! : new byte[description.Length]);
            var localCount = SliceCount(description.Length, sliceSize);
            for (var local = 0; local < localCount; local++)
            {
                if (intact)
                {
                    presentSlices[sliceIndex] = ReadSlice(bytes!, local, sliceSize);
                }
                else
                {
                    missing.Add((sliceIndex, file, local));
                }

                sliceIndex++;
            }

            volumes.Add(new DataVolume { Name = description.Name, Offset = offset, Bytes = file.Bytes });
            offset += description.Length;
        }

        if (missing.Count == 0)
        {
            return volumes;
        }

        var recovery = packets.Where(packet => packet.Type == "PAR 2.0\0RecvSlic")
            .Select(packet => (Exponent: BinaryPrimitives.ReadUInt32LittleEndian(packet.Body.AsSpan(0, 4)), Data: packet.Body.AsSpan(4).ToArray()))
            .GroupBy(item => item.Exponent)
            .Select(group => group.First())
            .OrderBy(item => item.Exponent)
            .Take(missing.Count)
            .ToList();

        if (recovery.Count < missing.Count)
        {
            throw new InvalidOperationException("Too few surviving volumes to satisfy PAR2 repair.");
        }

        var constants = BuildConstants(sliceIndex);
        var recovered = Recover(presentSlices, missing.Select(item => item.SliceIndex).ToList(), recovery, constants, sliceSize);
        foreach (var item in missing)
        {
            WriteSlice(item.File.Bytes, item.LocalSlice, sliceSize, recovered[item.SliceIndex]);
        }

        var repaired = new List<DataVolume>();
        offset = 0;
        foreach (var fileId in fileIds)
        {
            var description = descriptions[BinaryUtil.ToHex(fileId)];
            var file = volumes.First(volume => volume.Name == description.Name);
            var bytes = file.Bytes;
            if (!BinaryUtil.Md5(bytes).SequenceEqual(description.HashFull))
            {
                throw new InvalidOperationException("PAR2 repair or PAR2 verification failed.");
            }

            File.WriteAllBytes(Path.Combine(directory, description.Name), bytes);
            repaired.Add(new DataVolume { Name = description.Name, Offset = offset, Bytes = bytes });
            offset += bytes.Length;
        }

        return repaired;
    }

    private static Dictionary<int, byte[]> Recover(
        Dictionary<int, byte[]> present,
        List<int> missing,
        List<(uint Exponent, byte[] Data)> recovery,
        ushort[] constants,
        int sliceSize)
    {
        var words = sliceSize / 2;
        var result = missing.ToDictionary(index => index, _ => new byte[sliceSize]);
        var matrix = new ushort[missing.Count, missing.Count];
        for (var row = 0; row < missing.Count; row++)
        {
            for (var col = 0; col < missing.Count; col++)
            {
                matrix[row, col] = Field.Pow(constants[missing[col]], recovery[row].Exponent);
            }
        }

        var inverse = Invert(matrix);
        for (var word = 0; word < words; word++)
        {
            var rhs = new ushort[missing.Count];
            for (var row = 0; row < missing.Count; row++)
            {
                var value = ReadWord(recovery[row].Data, word);
                foreach (var pair in present)
                {
                    var contribution = Field.Mul(ReadWord(pair.Value, word), Field.Pow(constants[pair.Key], recovery[row].Exponent));
                    value = Field.Add(value, contribution);
                }

                rhs[row] = value;
            }

            for (var col = 0; col < missing.Count; col++)
            {
                ushort solved = 0;
                for (var row = 0; row < missing.Count; row++)
                {
                    solved = Field.Add(solved, Field.Mul(inverse[col, row], rhs[row]));
                }

                WriteWord(result[missing[col]], word, solved);
            }
        }

        return result;
    }

    private static ushort[,] Invert(ushort[,] matrix)
    {
        var n = matrix.GetLength(0);
        var work = new ushort[n, n * 2];
        for (var r = 0; r < n; r++)
        {
            for (var c = 0; c < n; c++)
            {
                work[r, c] = matrix[r, c];
            }

            work[r, n + r] = 1;
        }

        for (var col = 0; col < n; col++)
        {
            var pivot = col;
            while (pivot < n && work[pivot, col] == 0)
            {
                pivot++;
            }

            if (pivot == n)
            {
                throw new InvalidOperationException("PAR2 recovery matrix is not invertible.");
            }

            if (pivot != col)
            {
                for (var c = 0; c < n * 2; c++)
                {
                    (work[col, c], work[pivot, c]) = (work[pivot, c], work[col, c]);
                }
            }

            var inv = Field.Inv(work[col, col]);
            for (var c = 0; c < n * 2; c++)
            {
                work[col, c] = Field.Mul(work[col, c], inv);
            }

            for (var r = 0; r < n; r++)
            {
                if (r == col || work[r, col] == 0)
                {
                    continue;
                }

                var factor = work[r, col];
                for (var c = 0; c < n * 2; c++)
                {
                    work[r, c] = Field.Add(work[r, c], Field.Mul(factor, work[col, c]));
                }
            }
        }

        var inverse = new ushort[n, n];
        for (var r = 0; r < n; r++)
        {
            for (var c = 0; c < n; c++)
            {
                inverse[r, c] = work[r, n + c];
            }
        }

        return inverse;
    }

    private static int ChooseSliceSize(IReadOnlyList<InputFile> files)
    {
        var largest = files.Max(file => file.Bytes.Length);
        var size = Math.Max(4, largest);
        if (size % 4 != 0)
        {
            size += 4 - (size % 4);
        }

        return size;
    }

    private static List<byte[]> BuildSlices(IReadOnlyList<InputFile> files, int sliceSize)
    {
        var slices = new List<byte[]>();
        foreach (var file in files)
        {
            var count = SliceCount(file.Bytes.Length, sliceSize);
            for (var i = 0; i < count; i++)
            {
                slices.Add(ReadSlice(file.Bytes, i, sliceSize));
            }
        }

        return slices;
    }

    private static int SliceCount(int length, int sliceSize) => Math.Max(1, (length + sliceSize - 1) / sliceSize);

    private static byte[] ReadSlice(byte[] file, int index, int sliceSize)
    {
        var slice = new byte[sliceSize];
        var offset = index * sliceSize;
        if (offset < file.Length)
        {
            Buffer.BlockCopy(file, offset, slice, 0, Math.Min(sliceSize, file.Length - offset));
        }

        return slice;
    }

    private static void WriteSlice(byte[] file, int index, int sliceSize, byte[] slice)
    {
        var offset = index * sliceSize;
        var length = Math.Min(sliceSize, file.Length - offset);
        Buffer.BlockCopy(slice, 0, file, offset, length);
    }

    private static ushort[] BuildConstants(int sliceCount)
    {
        var constants = new List<ushort>();
        for (var n = 1; constants.Count < sliceCount; n++)
        {
            if (n % 3 != 0 && n % 5 != 0 && n % 17 != 0 && n % 257 != 0)
            {
                constants.Add(Field.Pow(2, (uint)n));
            }
        }

        return constants.ToArray();
    }

    private static byte[] ComputeRecoverySetId(int sliceSize, IReadOnlyList<InputFile> files)
    {
        using var stream = new MemoryStream();
        BinaryUtil.WriteU64Le(stream, (ulong)sliceSize);
        BinaryUtil.WriteU32Le(stream, (uint)files.Count);
        foreach (var file in files)
        {
            stream.Write(file.FileId);
        }

        return BinaryUtil.Md5(stream.ToArray());
    }

    private static byte[] CreateMainPacket(byte[] recoverySetId, int sliceSize, IReadOnlyList<InputFile> files)
    {
        using var body = new MemoryStream();
        BinaryUtil.WriteU64Le(body, (ulong)sliceSize);
        BinaryUtil.WriteU32Le(body, (uint)files.Count);
        foreach (var file in files)
        {
            body.Write(file.FileId);
        }

        return CreatePacket(recoverySetId, "PAR 2.0\0Main\0\0\0\0", body.ToArray());
    }

    private static byte[] CreateFileDescriptionPacket(byte[] recoverySetId, InputFile file)
    {
        using var body = new MemoryStream();
        body.Write(file.FileId);
        body.Write(file.HashFull);
        body.Write(file.Hash16k);
        BinaryUtil.WriteU64Le(body, (ulong)file.Bytes.Length);
        var name = Encoding.ASCII.GetBytes(file.Name);
        body.Write(name);
        while (body.Length % 4 != 0)
        {
            body.WriteByte(0);
        }

        return CreatePacket(recoverySetId, "PAR 2.0\0FileDesc", body.ToArray());
    }

    private static byte[] CreateIfscPacket(byte[] recoverySetId, InputFile file, int sliceSize)
    {
        using var body = new MemoryStream();
        body.Write(file.FileId);
        var count = SliceCount(file.Bytes.Length, sliceSize);
        for (var i = 0; i < count; i++)
        {
            var slice = ReadSlice(file.Bytes, i, sliceSize);
            body.Write(BinaryUtil.Md5(slice));
            BinaryUtil.WriteU32Le(body, BinaryUtil.Crc32(slice));
        }

        return CreatePacket(recoverySetId, "PAR 2.0\0IFSC\0\0\0\0", body.ToArray());
    }

    private static byte[] CreateCreatorPacket(byte[] recoverySetId)
    {
        var creator = Encoding.ASCII.GetBytes("CryptoDataStore");
        var body = new byte[(creator.Length + 3) / 4 * 4];
        Buffer.BlockCopy(creator, 0, body, 0, creator.Length);
        return CreatePacket(recoverySetId, "PAR 2.0\0Creator\0", body);
    }

    private static byte[] CreateRecoveryPacket(byte[] recoverySetId, uint exponent, IReadOnlyList<byte[]> slices, int sliceSize)
    {
        var constants = BuildConstants(slices.Count);
        var data = new byte[sliceSize];
        var words = sliceSize / 2;
        for (var word = 0; word < words; word++)
        {
            ushort value = 0;
            for (var i = 0; i < slices.Count; i++)
            {
                value = Field.Add(value, Field.Mul(ReadWord(slices[i], word), Field.Pow(constants[i], exponent)));
            }

            WriteWord(data, word, value);
        }

        using var body = new MemoryStream();
        BinaryUtil.WriteU32Le(body, exponent);
        body.Write(data);
        return CreatePacket(recoverySetId, "PAR 2.0\0RecvSlic", body.ToArray());
    }

    private static byte[] CreatePacket(byte[] recoverySetId, string type, byte[] body)
    {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        var length = 64 + body.Length;
        using var hashInput = new MemoryStream();
        hashInput.Write(recoverySetId);
        hashInput.Write(typeBytes);
        hashInput.Write(body);
        var packetHash = BinaryUtil.Md5(hashInput.ToArray());

        using var packet = new MemoryStream();
        packet.Write(Magic);
        BinaryUtil.WriteU64Le(packet, (ulong)length);
        packet.Write(packetHash);
        packet.Write(recoverySetId);
        packet.Write(typeBytes);
        packet.Write(body);
        return packet.ToArray();
    }

    private static List<Par2Packet> ReadPackets(byte[] bytes)
    {
        var packets = new List<Par2Packet>();
        var offset = 0;
        while (offset + 64 <= bytes.Length)
        {
            if (!bytes.AsSpan(offset, 8).SequenceEqual(Magic))
            {
                offset++;
                continue;
            }

            var length = (int)BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(offset + 8, 8));
            if (length < 64 || offset + length > bytes.Length)
            {
                break;
            }

            packets.Add(new Par2Packet
            {
                Type = Encoding.ASCII.GetString(bytes, offset + 48, 16),
                Body = bytes.AsSpan(offset + 64, length - 64).ToArray()
            });
            offset += length;
        }

        return packets;
    }

    private static FileDescription ParseDescription(Par2Packet packet)
    {
        var nameBytes = packet.Body.AsSpan(56).ToArray();
        var name = Encoding.ASCII.GetString(nameBytes).TrimEnd('\0');
        return new FileDescription
        {
            FileId = packet.Body.AsSpan(0, 16).ToArray(),
            HashFull = packet.Body.AsSpan(16, 16).ToArray(),
            Length = (int)BinaryPrimitives.ReadUInt64LittleEndian(packet.Body.AsSpan(48, 8)),
            Name = name
        };
    }

    private static ushort ReadWord(byte[] slice, int word) => BinaryPrimitives.ReadUInt16LittleEndian(slice.AsSpan(word * 2, 2));

    private static void WriteWord(byte[] slice, int word, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(slice.AsSpan(word * 2, 2), value);

    private static byte[] Concat(IEnumerable<byte[]> parts)
    {
        using var stream = new MemoryStream();
        foreach (var part in parts)
        {
            stream.Write(part);
        }

        return stream.ToArray();
    }

    private sealed class InputFile
    {
        public InputFile(string name, byte[] bytes)
        {
            Name = name;
            Bytes = bytes;
            HashFull = BinaryUtil.Md5(bytes);
            Hash16k = BinaryUtil.Md5(bytes.AsSpan(0, Math.Min(16384, bytes.Length)).ToArray());
            using var stream = new MemoryStream();
            stream.Write(Hash16k);
            BinaryUtil.WriteU64Le(stream, (ulong)bytes.Length);
            stream.Write(Encoding.ASCII.GetBytes(name));
            FileId = BinaryUtil.Md5(stream.ToArray());
        }

        public string Name { get; }
        public byte[] Bytes { get; }
        public byte[] HashFull { get; }
        public byte[] Hash16k { get; }
        public byte[] FileId { get; }
    }

    private sealed class FileDescription
    {
        public required byte[] FileId { get; init; }
        public required byte[] HashFull { get; init; }
        public required int Length { get; init; }
        public required string Name { get; init; }
    }

    private sealed class Par2Packet
    {
        public required string Type { get; init; }
        public required byte[] Body { get; init; }
    }

    private sealed class ByteArrayComparer : IComparer<byte[]>
    {
        public static readonly ByteArrayComparer Instance = new();

        public int Compare(byte[]? x, byte[]? y)
        {
            if (x == null || y == null)
            {
                return 0;
            }

            for (var i = 0; i < Math.Min(x.Length, y.Length); i++)
            {
                var cmp = x[i].CompareTo(y[i]);
                if (cmp != 0)
                {
                    return cmp;
                }
            }

            return x.Length.CompareTo(y.Length);
        }
    }

    private sealed class Gf16
    {
        private readonly ushort[] _exp = new ushort[131072];
        private readonly ushort[] _log = new ushort[65536];

        public Gf16()
        {
            ushort x = 1;
            for (var i = 0; i < 65535; i++)
            {
                _exp[i] = x;
                _log[x] = (ushort)i;
                x = MulUnreduced(x, 2);
            }

            for (var i = 65535; i < _exp.Length; i++)
            {
                _exp[i] = _exp[i - 65535];
            }
        }

        public ushort Add(ushort a, ushort b) => (ushort)(a ^ b);

        public ushort Mul(ushort a, ushort b)
        {
            if (a == 0 || b == 0)
            {
                return 0;
            }

            return _exp[_log[a] + _log[b]];
        }

        public ushort Inv(ushort a) => _exp[65535 - _log[a]];

        public ushort Pow(ushort a, uint exponent)
        {
            if (exponent == 0)
            {
                return 1;
            }

            if (a == 0)
            {
                return 0;
            }

            return _exp[(_log[a] * exponent) % 65535];
        }

        private static ushort MulUnreduced(ushort a, ushort b)
        {
            uint result = 0;
            uint left = a;
            uint right = b;
            for (var i = 0; i < 16; i++)
            {
                if ((right & 1) != 0)
                {
                    result ^= left;
                }

                var high = (left & 0x8000) != 0;
                left <<= 1;
                if (high)
                {
                    left ^= 0x1100B;
                }

                right >>= 1;
            }

            return (ushort)result;
        }
    }
}
