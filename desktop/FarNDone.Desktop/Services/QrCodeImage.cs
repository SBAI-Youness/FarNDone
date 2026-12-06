using Avalonia.Media.Imaging;
using QRCoder;

namespace FarNDone.Desktop.Services;

public static class QrCodeImage
{
    /// <summary>Draws a QR code for this text, as an image the window can show.</summary>
    public static Bitmap Create(string text)
    {
        using var generator = new QRCodeGenerator();
        // Level M: the code can still be read if about 15% of it is damaged or badly lit
        using QRCodeData data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        // A PNG image, 10 pixels per square. PngByteQRCode works the same on Linux and Windows.
        // No white margin: the white card around the image already gives the margin scanners need.
        byte[] png = new PngByteQRCode(data).GetGraphic(10, drawQuietZones: false);
        return new Bitmap(new MemoryStream(png));
    }
}
