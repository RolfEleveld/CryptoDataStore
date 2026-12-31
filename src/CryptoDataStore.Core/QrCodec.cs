using System.Drawing;
using System.Drawing.Imaging;
using QRCoder;
using ZXing;
using ZXing.Common;
using ZXing.Windows.Compatibility;

namespace CryptoDataStore.Core;

public static class QrCodec
{
    public static void WriteShare(byte[] shareBytes, string path)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(shareBytes, QRCodeGenerator.ECCLevel.H);
        var png = new PngByteQRCode(data);
        File.WriteAllBytes(path, png.GetGraphic(8));
    }

    public static byte[] ReadShare(string path)
    {
        using var bitmap = (Bitmap)Image.FromFile(path);
        var reader = new BarcodeReader
        {
            AutoRotate = true,
            Options = new DecodingOptions
            {
                TryHarder = true,
                PossibleFormats = [BarcodeFormat.QR_CODE]
            }
        };

        var result = reader.Decode(bitmap) ?? throw new InvalidOperationException("QR share could not be decoded.");
        if (result.RawBytes is { Length: > 0 })
        {
            return result.RawBytes;
        }

        throw new InvalidOperationException("QR share did not contain binary share bytes.");
    }
}
