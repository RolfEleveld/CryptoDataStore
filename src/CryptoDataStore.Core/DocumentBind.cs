using System.Security.Cryptography;
using System.Text;

namespace CryptoDataStore.Core;

public static class DocumentBind
{
    public static byte[] HashDocument(byte[] documentBytes) => BinaryUtil.Sha256(documentBytes);

    public static byte[] Mask(byte[] keyMaterial, byte[] containerId, byte[] documentHash)
    {
        var mask = HKDF.DeriveKey(HashAlgorithmName.SHA256, documentHash, keyMaterial.Length, containerId, Encoding.ASCII.GetBytes("CDS1-doc-bind"));
        return BinaryUtil.Xor(keyMaterial, mask);
    }
}
