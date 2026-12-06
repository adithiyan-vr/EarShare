using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EarShare.Core.Qr;

namespace EarShare.App;

public static class QrRenderer
{
    public static BitmapSource RenderToBitmap(string payload, int pixelsPerModule = 6, int quietZoneModules = 2)
    {
        QrMatrix matrix = QrCodeGenerator.Encode(payload);
        int totalModules = matrix.Size + quietZoneModules * 2;
        int imgSize = totalModules * pixelsPerModule;

        var bitmap = new WriteableBitmap(imgSize, imgSize, 96, 96, PixelFormats.Bgra32, null);
        byte[] pixels = new byte[imgSize * imgSize * 4];

        // Fill white background
        Array.Fill(pixels, (byte)255);

        for (int my = 0; my < matrix.Size; my++)
        {
            for (int mx = 0; mx < matrix.Size; mx++)
            {
                if (!matrix.Modules[my, mx]) continue;

                int startY = (my + quietZoneModules) * pixelsPerModule;
                int startX = (mx + quietZoneModules) * pixelsPerModule;

                for (int py = 0; py < pixelsPerModule; py++)
                {
                    int rowOffset = (startY + py) * imgSize * 4;
                    for (int px = 0; px < pixelsPerModule; px++)
                    {
                        int idx = rowOffset + (startX + px) * 4;
                        pixels[idx] = 0x15;     // B
                        pixels[idx + 1] = 0x18; // G
                        pixels[idx + 2] = 0x23; // R
                        pixels[idx + 3] = 0xFF; // A
                    }
                }
            }
        }

        bitmap.WritePixels(new Int32Rect(0, 0, imgSize, imgSize), pixels, imgSize * 4, 0);
        bitmap.Freeze();
        return bitmap;
    }
}
