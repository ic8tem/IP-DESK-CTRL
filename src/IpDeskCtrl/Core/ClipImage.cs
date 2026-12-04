using System;
using SkiaSharp;

namespace IpDeskCtrl.Core
{
    /// <summary>
    /// (miglioria di Claude) Immagini negli appunti tra sistemi diversi: viaggiano come PNG; Windows le tiene come DIB
    /// (bitmap), Linux e macOS come PNG. Qui le conversioni.
    /// </summary>
    public static class ClipImage
    {
        /// <summary>File BMP (da CF_DIB) → PNG; null se non si riesce a leggere.</summary>
        public static byte[]? BmpToPng(byte[] bmp)
        {
            try
            {
                using var b = SKBitmap.Decode(bmp);
                if (b == null) return null;
                using var img = SKImage.FromBitmap(b);
                using var data = img.Encode(SKEncodedImageFormat.Png, 100);
                return data?.ToArray();
            }
            catch { return null; }
        }

        /// <summary>PNG (o altro formato leggibile) → file BMP a 32 bit, righe dal basso come vuole CF_DIB.</summary>
        public static byte[]? PngToBmp(byte[] png)
        {
            try
            {
                using var src = SKBitmap.Decode(png);
                if (src == null || src.Width <= 0 || src.Height <= 0) return null;
                using var b = new SKBitmap(new SKImageInfo(src.Width, src.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul));
                if (!src.CopyTo(b, SKColorType.Bgra8888)) using (var c = new SKCanvas(b)) c.DrawBitmap(src, 0, 0);
                int w = b.Width, h = b.Height, row = w * 4, size = row * h;
                var bmp = new byte[14 + 40 + size];
                bmp[0] = (byte)'B'; bmp[1] = (byte)'M';
                BitConverter.GetBytes(bmp.Length).CopyTo(bmp, 2);
                BitConverter.GetBytes(54).CopyTo(bmp, 10);
                BitConverter.GetBytes(40).CopyTo(bmp, 14);
                BitConverter.GetBytes(w).CopyTo(bmp, 18);
                BitConverter.GetBytes(h).CopyTo(bmp, 22);          // positiva: righe dal basso
                BitConverter.GetBytes((short)1).CopyTo(bmp, 26);
                BitConverter.GetBytes((short)32).CopyTo(bmp, 28);
                BitConverter.GetBytes(size).CopyTo(bmp, 34);
                var px = b.GetPixelSpan();
                for (int y = 0; y < h; y++) px.Slice(y * b.RowBytes, row).CopyTo(bmp.AsSpan(54 + (h - 1 - y) * row, row));
                return bmp;
            }
            catch { return null; }
        }
    }
}
