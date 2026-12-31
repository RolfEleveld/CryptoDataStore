using System.Text.Json;

namespace CryptoDataStore.Core;

public sealed class CdsManifest
{
    public required string container_id { get; set; }
    public int format_version { get; set; } = 1;
    public int algorithm_id { get; set; } = 1;
    public int recovery_id { get; set; } = 1;
    public int share_scheme_id { get; set; } = 1;
    public bool password_required { get; set; }
    public bool compressed { get; set; }
    public bool document_bound { get; set; }
    public int share_threshold { get; set; }
    public int share_count { get; set; }
    public long sealed_len { get; set; }
    public required string sealed_sha256 { get; set; }
    public int data_volume_count { get; set; }
    public int survive_loss_count { get; set; }
    public string? document_sha256 { get; set; }
    public List<ManifestVolume> data_volumes { get; set; } = [];
    public List<ManifestFile> recovery_files { get; set; } = [];
}

public sealed class ManifestVolume
{
    public required string name { get; set; }
    public long offset { get; set; }
    public long length { get; set; }
    public required string sha256 { get; set; }
}

public sealed class ManifestFile
{
    public required string name { get; set; }
    public long length { get; set; }
    public required string sha256 { get; set; }
}

public sealed class SealResult
{
    public required string ManifestPath { get; init; }
    public required string ContainerId { get; init; }
    public required IReadOnlyList<string> SharePaths { get; init; }
    public required IReadOnlyList<string> QrPaths { get; init; }
}

public static class Archive
{
    public static SealResult Protect(
        IReadOnlyList<string> paths,
        string outputDirectory,
        int shareThreshold = 2,
        int shareCount = 3,
        string? password = null,
        string? documentPath = null,
        bool compress = false,
        int dataVolumeCount = 4,
        int surviveLossCount = 1,
        IReadOnlyList<string>? shareLabels = null)
    {
        Directory.CreateDirectory(outputDirectory);
        var files = paths.Select(path => new CdsFileEntry
        {
            Name = Path.GetFileName(path),
            Bytes = File.ReadAllBytes(path)
        }).ToList();

        var payload = Payload.Pack(files, compress);
        var containerId = BinaryUtil.RandomBytes(16);
        var dataKey = BinaryUtil.RandomBytes(32);
        var nonce = BinaryUtil.RandomBytes(12);
        var passwordMode = !string.IsNullOrEmpty(password);
        var documentBound = !string.IsNullOrEmpty(documentPath);

        byte[] keyMaterial = passwordMode
            ? Seal.SerializePasswordMaterial(Seal.WrapDataKey(dataKey, containerId, password!))
            : dataKey;

        string? documentHashHex = null;
        if (documentBound)
        {
            var documentHash = DocumentBind.HashDocument(File.ReadAllBytes(documentPath!));
            documentHashHex = BinaryUtil.ToHex(documentHash);
            keyMaterial = DocumentBind.Mask(keyMaterial, containerId, documentHash);
        }

        var shares = Shamir.Split(keyMaterial, shareThreshold, shareCount);
        var sharePaths = new List<string>();
        var qrPaths = new List<string>();
        foreach (var share in shares)
        {
            var shareFile = KeyShare.Create(containerId, passwordMode, documentBound, (byte)shareThreshold, (byte)shareCount, share.Index, share.Payload);
            var sharePath = Path.Combine(outputDirectory, KeyShare.FileName(containerId, share.Index));
            File.WriteAllBytes(sharePath, shareFile.Bytes);
            sharePaths.Add(sharePath);

            var qrPath = Path.Combine(outputDirectory, KeyShare.QrFileName(containerId, share.Index));
            QrCodec.WriteShare(shareFile.Bytes, qrPath);
            qrPaths.Add(qrPath);

            if (shareLabels != null && share.Index <= shareLabels.Count)
            {
                File.WriteAllText(Path.Combine(outputDirectory, $"{shareLabels[share.Index - 1]}.share.txt"), sharePath);
            }
        }

        var sealedObject = Seal.Protect(payload, dataKey, containerId, nonce, passwordMode, compress, documentBound);
        File.WriteAllBytes(Path.Combine(outputDirectory, $"{BinaryUtil.ToHex(containerId)}.cds"), sealedObject.Bytes);

        var volumes = Volumes.Split(sealedObject.Bytes, containerId, dataVolumeCount);
        foreach (var volume in volumes)
        {
            File.WriteAllBytes(Path.Combine(outputDirectory, volume.Name), volume.Bytes);
        }

        var recovery = Par2.Create(outputDirectory, volumes, surviveLossCount);
        var manifest = new CdsManifest
        {
            container_id = BinaryUtil.ToHex(containerId),
            password_required = passwordMode,
            compressed = compress,
            document_bound = documentBound,
            share_threshold = shareThreshold,
            share_count = shareCount,
            sealed_len = sealedObject.Bytes.Length,
            sealed_sha256 = BinaryUtil.ToHex(BinaryUtil.Sha256(sealedObject.Bytes)),
            data_volume_count = dataVolumeCount,
            survive_loss_count = surviveLossCount,
            document_sha256 = documentHashHex,
            data_volumes = volumes.Select(volume => new ManifestVolume
            {
                name = volume.Name,
                offset = volume.Offset,
                length = volume.Bytes.Length,
                sha256 = BinaryUtil.ToHex(BinaryUtil.Sha256(volume.Bytes))
            }).ToList(),
            recovery_files = recovery.Select(file => new ManifestFile
            {
                name = file.Name,
                length = file.Bytes.Length,
                sha256 = BinaryUtil.ToHex(BinaryUtil.Sha256(file.Bytes))
            }).ToList()
        };

        var manifestPath = Path.Combine(outputDirectory, $"{manifest.container_id}.cdsman");
        var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(manifestPath, json);
        File.WriteAllText(Path.Combine(outputDirectory, $"{manifest.container_id}.copy.cdsman"), json);

        return new SealResult
        {
            ManifestPath = manifestPath,
            ContainerId = manifest.container_id,
            SharePaths = sharePaths,
            QrPaths = qrPaths
        };
    }

    public static IReadOnlyList<string> Unprotect(
        string manifestPath,
        IReadOnlyList<string> sharePaths,
        string outputDirectory,
        string? password = null,
        string? documentPath = null)
    {
        var manifestDirectory = Path.GetDirectoryName(Path.GetFullPath(manifestPath))!;
        var manifest = JsonSerializer.Deserialize<CdsManifest>(File.ReadAllText(manifestPath))
            ?? throw new InvalidOperationException("Manifest could not be read.");

        var shares = sharePaths.Select(path =>
        {
            var bytes = path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? QrCodec.ReadShare(path) : File.ReadAllBytes(path);
            return KeyShare.Parse(bytes);
        }).ToList();

        if (shares.Count < manifest.share_threshold)
        {
            throw new InvalidOperationException("Fewer than the required secret shares were provided.");
        }

        var selected = shares.Take(manifest.share_threshold).ToList();
        if (selected.Any(share => BinaryUtil.ToHex(share.ContainerId) != manifest.container_id))
        {
            throw new InvalidOperationException("Share container identifier does not match the manifest.");
        }

        var keyMaterial = Shamir.Combine(selected.Select(share => new CdsShare { Index = share.Index, Payload = share.Payload }).ToList());
        if (manifest.document_bound)
        {
            if (string.IsNullOrEmpty(documentPath))
            {
                throw new InvalidOperationException("A required frozen document is missing.");
            }

            var documentHash = DocumentBind.HashDocument(File.ReadAllBytes(documentPath));
            if (BinaryUtil.ToHex(documentHash) != manifest.document_sha256)
            {
                throw new InvalidOperationException("Frozen document hash does not match the manifest.");
            }

            keyMaterial = DocumentBind.Mask(keyMaterial, BinaryUtil.FromHex(manifest.container_id), documentHash);
        }

        byte[] dataKey;
        if (manifest.password_required)
        {
            if (string.IsNullOrEmpty(password))
            {
                throw new InvalidOperationException("Password required and missing.");
            }

            dataKey = Seal.UnwrapDataKey(Seal.ParsePasswordMaterial(keyMaterial), BinaryUtil.FromHex(manifest.container_id), password);
        }
        else
        {
            dataKey = keyMaterial;
        }

        var volumeNames = manifest.data_volumes.Select(volume => volume.name).ToList();
        var recoveryNames = manifest.recovery_files.Select(file => file.name).ToList();
        var repaired = Par2.Repair(manifestDirectory, volumeNames, recoveryNames);
        var ordered = new List<DataVolume>();
        foreach (var expected in manifest.data_volumes)
        {
            var actual = repaired.First(volume => volume.Name == expected.name);
            if (BinaryUtil.ToHex(BinaryUtil.Sha256(actual.Bytes)) != expected.sha256)
            {
                throw new InvalidOperationException("Reassembled volume hash does not match the manifest.");
            }

            ordered.Add(new DataVolume { Name = actual.Name, Offset = expected.offset, Bytes = actual.Bytes });
        }

        var sealedBytes = Volumes.Join(ordered, (int)manifest.sealed_len);
        if (BinaryUtil.ToHex(BinaryUtil.Sha256(sealedBytes)) != manifest.sealed_sha256)
        {
            throw new InvalidOperationException("Reassembled sealed object fails SHA-256.");
        }

        var payload = Seal.Unprotect(sealedBytes, dataKey);
        var files = Payload.Unpack(payload, manifest.compressed);
        Directory.CreateDirectory(outputDirectory);
        var written = new List<string>();
        foreach (var file in files)
        {
            var path = Path.Combine(outputDirectory, file.Name);
            File.WriteAllBytes(path, file.Bytes);
            written.Add(path);
        }

        return written;
    }
}
