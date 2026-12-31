using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace CryptoDataStore.Core;

public sealed class SealedObject
{
    public required byte[] Bytes { get; init; }
    public required byte[] ContainerId { get; init; }
    public required byte[] DataKey { get; init; }
    public required bool PasswordMode { get; init; }
    public required bool Compressed { get; init; }
    public required bool DocumentBound { get; init; }
}

public sealed class PasswordWrap
{
    public required byte[] Salt { get; init; }
    public required byte[] WrapNonce { get; init; }
    public required byte[] WrappedKey { get; init; }
    public required byte[] WrapTag { get; init; }
}

public static class Seal
{
    public const ushort PasswordFlag = 1;
    public const ushort CompressedFlag = 2;
    public const ushort DocumentFlag = 4;

    public static SealedObject Protect(byte[] payload, byte[] dataKey, byte[] containerId, byte[] nonce, bool passwordMode, bool compressed, bool documentBound)
    {
        var flags = (ushort)((passwordMode ? PasswordFlag : 0) | (compressed ? CompressedFlag : 0) | (documentBound ? DocumentFlag : 0));
        using var headerStream = new MemoryStream();
        headerStream.Write("CDS1"u8);
        BinaryUtil.WriteU16Be(headerStream, 1);
        BinaryUtil.WriteU16Be(headerStream, 1);
        BinaryUtil.WriteU16Be(headerStream, flags);
        headerStream.Write(containerId);
        headerStream.Write(nonce);
        BinaryUtil.WriteU64Be(headerStream, (ulong)payload.Length);
        var header = headerStream.ToArray();
        if (header.Length != 46)
        {
            throw new InvalidOperationException("Sealed header length is invalid.");
        }

        var ciphertext = new byte[payload.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(dataKey, 16);
        aes.Encrypt(nonce, payload, ciphertext, tag, header);

        var sealedBytes = new byte[header.Length + ciphertext.Length + tag.Length];
        Buffer.BlockCopy(header, 0, sealedBytes, 0, header.Length);
        Buffer.BlockCopy(ciphertext, 0, sealedBytes, header.Length, ciphertext.Length);
        Buffer.BlockCopy(tag, 0, sealedBytes, header.Length + ciphertext.Length, tag.Length);

        return new SealedObject
        {
            Bytes = sealedBytes,
            ContainerId = containerId,
            DataKey = dataKey,
            PasswordMode = passwordMode,
            Compressed = compressed,
            DocumentBound = documentBound
        };
    }

    public static byte[] Unprotect(byte[] sealedBytes, byte[] dataKey)
    {
        var header = ParseHeader(sealedBytes);
        var ciphertext = sealedBytes.AsSpan(46, (int)header.CiphertextLength).ToArray();
        var tag = sealedBytes.AsSpan(46 + (int)header.CiphertextLength, 16).ToArray();
        var plaintext = new byte[ciphertext.Length];
        using var aes = new AesGcm(dataKey, 16);
        aes.Decrypt(header.Nonce, ciphertext, tag, plaintext, sealedBytes.AsSpan(0, 46));
        return plaintext;
    }

    public static SealedHeader ParseHeader(byte[] sealedBytes)
    {
        if (sealedBytes.Length < 62)
        {
            throw new InvalidOperationException("Sealed object is truncated.");
        }

        if (Encoding.ASCII.GetString(sealedBytes, 0, 4) != "CDS1")
        {
            throw new InvalidOperationException("Sealed object magic is invalid.");
        }

        var version = BinaryUtil.ReadU16Be(sealedBytes.AsSpan(4, 2));
        var algorithm = BinaryUtil.ReadU16Be(sealedBytes.AsSpan(6, 2));
        var flags = BinaryUtil.ReadU16Be(sealedBytes.AsSpan(8, 2));
        if (version != 1 || algorithm != 1 || (flags & ~0x7) != 0)
        {
            throw new InvalidOperationException("Sealed object format is unsupported.");
        }

        var ciphertextLength = BinaryUtil.ReadU64Be(sealedBytes.AsSpan(38, 8));
        if ((ulong)sealedBytes.Length != 46 + ciphertextLength + 16)
        {
            throw new InvalidOperationException("Sealed object length does not match the header.");
        }

        return new SealedHeader
        {
            Flags = flags,
            ContainerId = sealedBytes.AsSpan(10, 16).ToArray(),
            Nonce = sealedBytes.AsSpan(26, 12).ToArray(),
            CiphertextLength = ciphertextLength,
            PasswordMode = (flags & PasswordFlag) != 0,
            Compressed = (flags & CompressedFlag) != 0,
            DocumentBound = (flags & DocumentFlag) != 0
        };
    }

    public static PasswordWrap WrapDataKey(byte[] dataKey, byte[] containerId, string password)
    {
        var salt = BinaryUtil.RandomBytes(16);
        var wrapNonce = BinaryUtil.RandomBytes(12);
        var wrappingKey = DeriveWrappingKey(password, salt);
        var aad = BuildWrapAad(containerId, salt, wrapNonce);
        var wrapped = new byte[32];
        var tag = new byte[16];
        using var aes = new AesGcm(wrappingKey, 16);
        aes.Encrypt(wrapNonce, dataKey, wrapped, tag, aad);
        return new PasswordWrap
        {
            Salt = salt,
            WrapNonce = wrapNonce,
            WrappedKey = wrapped,
            WrapTag = tag
        };
    }

    public static byte[] UnwrapDataKey(PasswordWrap wrap, byte[] containerId, string password)
    {
        var wrappingKey = DeriveWrappingKey(password, wrap.Salt);
        var aad = BuildWrapAad(containerId, wrap.Salt, wrap.WrapNonce);
        var dataKey = new byte[32];
        using var aes = new AesGcm(wrappingKey, 16);
        aes.Decrypt(wrap.WrapNonce, wrap.WrappedKey, wrap.WrapTag, dataKey, aad);
        return dataKey;
    }

    public static byte[] SerializePasswordMaterial(PasswordWrap wrap)
    {
        using var stream = new MemoryStream();
        BinaryUtil.WriteU16Be(stream, 1);
        stream.Write(wrap.Salt);
        BinaryUtil.WriteU32Be(stream, 65536);
        BinaryUtil.WriteU32Be(stream, 3);
        BinaryUtil.WriteU32Be(stream, 1);
        stream.Write(wrap.WrapNonce);
        stream.Write(wrap.WrappedKey);
        stream.Write(wrap.WrapTag);
        return stream.ToArray();
    }

    public static PasswordWrap ParsePasswordMaterial(byte[] material)
    {
        if (material.Length != 86)
        {
            throw new InvalidOperationException("Password key material length is invalid.");
        }

        if (BinaryUtil.ReadU16Be(material.AsSpan(0, 2)) != 1 ||
            BinaryUtil.ReadU32Be(material.AsSpan(18, 4)) != 65536 ||
            BinaryUtil.ReadU32Be(material.AsSpan(22, 4)) != 3 ||
            BinaryUtil.ReadU32Be(material.AsSpan(26, 4)) != 1)
        {
            throw new InvalidOperationException("Password key material parameters are unsupported.");
        }

        return new PasswordWrap
        {
            Salt = material.AsSpan(2, 16).ToArray(),
            WrapNonce = material.AsSpan(30, 12).ToArray(),
            WrappedKey = material.AsSpan(42, 32).ToArray(),
            WrapTag = material.AsSpan(74, 16).ToArray()
        };
    }

    private static byte[] DeriveWrappingKey(string password, byte[] salt)
    {
        using var argon2 = new Argon2id(BinaryUtil.Utf8(password))
        {
            Salt = salt,
            MemorySize = 65536,
            Iterations = 3,
            DegreeOfParallelism = 1
        };
        return argon2.GetBytes(32);
    }

    private static byte[] BuildWrapAad(byte[] containerId, byte[] salt, byte[] wrapNonce)
    {
        using var stream = new MemoryStream();
        stream.Write("CDSW"u8);
        stream.Write(containerId);
        BinaryUtil.WriteU16Be(stream, 1);
        stream.Write(salt);
        BinaryUtil.WriteU32Be(stream, 65536);
        BinaryUtil.WriteU32Be(stream, 3);
        BinaryUtil.WriteU32Be(stream, 1);
        stream.Write(wrapNonce);
        return stream.ToArray();
    }
}

public sealed class SealedHeader
{
    public required ushort Flags { get; init; }
    public required byte[] ContainerId { get; init; }
    public required byte[] Nonce { get; init; }
    public required ulong CiphertextLength { get; init; }
    public required bool PasswordMode { get; init; }
    public required bool Compressed { get; init; }
    public required bool DocumentBound { get; init; }
}
