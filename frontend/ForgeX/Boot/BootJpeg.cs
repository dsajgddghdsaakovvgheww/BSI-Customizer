using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ForgeX.Boot;

public sealed record BootJpegSlot(int Start, int End, int Width, int Height, int Size);

// Static wallpaper support: find the boot wallpaper JPEG slots inside HD-Player.exe and refit
// the chosen image into each slot at the slot's original size.
public static class BootJpeg
{
    public static (int Width, int Height)? JpegDimensions(byte[] blob, int start, int end)
    {
        int i = start + 2;
        while (i < end - 9)
        {
            if (blob[i] != 0xFF)
            {
                i++;
                continue;
            }
            int m = blob[i + 1];
            if (m is 0xC0 or 0xC1 or 0xC2 or 0xC3)
            {
                int h = (blob[i + 5] << 8) | blob[i + 6];
                int w = (blob[i + 7] << 8) | blob[i + 8];
                return (w, h);
            }
            if (m is 0xD8 or 0x01 || (m >= 0xD0 && m <= 0xD7))
            {
                i += 2;
                continue;
            }
            if (i + 4 > end) break;
            i += 2 + ((blob[i + 2] << 8) | blob[i + 3]);
        }
        return null;
    }

    public static List<BootJpegSlot> FindBootJpegs(byte[] data)
    {
        var result = new List<BootJpegSlot>();
        int pos = 0;
        while (true)
        {
            int start = IndexOf(data, 0xFF, 0xD8, 0xFF, pos);
            if (start < 0) break;
            int e = IndexOf(data, 0xFF, 0xD9, -1, start);
            if (e < 0) break;
            e += 2;
            var dims = JpegDimensions(data, start, e);
            int size = e - start;
            if (dims is { } d && size > 15000 && d.Width < 6000 && d.Height < 6000)
            {
                double ratio = Math.Max(d.Width / (double)d.Height, d.Height / (double)d.Width);
                if (ratio > 1.5 && ratio < 2.2)
                    result.Add(new BootJpegSlot(start, e, d.Width, d.Height, size));
            }
            pos = e;
        }
        return result;
    }

    private static int IndexOf(byte[] data, byte b0, byte b1, int b2, int from)
    {
        int end = data.Length - (b2 >= 0 ? 3 : 2);
        for (int i = Math.Max(0, from); i <= end; i++)
        {
            if (data[i] != b0 || data[i + 1] != b1) continue;
            if (b2 < 0 || data[i + 2] == b2) return i;
        }
        return -1;
    }

    public static BitmapSource LoadImage(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            frame.Freeze();
            return frame;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException or FileFormatException)
        {
            throw new PatchException("Could not open the image:\n" + ex.Message);
        }
    }

    private static BitmapSource Prepare(BitmapSource src)
    {
        var rgb = new FormatConvertedBitmap(src, PixelFormats.Bgr24, null, 0);
        rgb.Freeze();
        return rgb;
    }

    private static BitmapSource CenterCrop(BitmapSource src, int tw, int th)
    {
        double ar = (double)tw / th;
        int w = src.PixelWidth, h = src.PixelHeight;
        int cw, ch, cx, cy;
        if (w / (double)h > ar)
        {
            cw = Math.Min(w, Math.Max(1, (int)(h * ar)));
            ch = h;
            cx = (w - cw) / 2;
            cy = 0;
        }
        else
        {
            ch = Math.Min(h, Math.Max(1, (int)(w / ar)));
            cw = w;
            cx = 0;
            cy = (h - ch) / 2;
        }
        var crop = new CroppedBitmap(src, new Int32Rect(cx, cy, cw, ch));
        crop.Freeze();
        return crop;
    }

    public static BitmapSource Resize(BitmapSource src, int w, int h)
    {
        var scale = new ScaleTransform(w / (double)src.PixelWidth, h / (double)src.PixelHeight);
        scale.Freeze();
        var tb = new TransformedBitmap(src, scale);
        tb.Freeze();
        return tb;
    }

    public static byte[] EncodeJpeg(BitmapSource image, int quality)
    {
        var enc = new JpegBitmapEncoder { QualityLevel = quality };
        enc.Frames.Add(BitmapFrame.Create(image));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    /// <summary>JPEG of at most targetSize bytes (zero padded): same-size slot replacement.</summary>
    public static byte[] MakeBootJpeg(BitmapSource source, int tw, int th, int targetSize)
    {
        var src = CenterCrop(Prepare(source), tw, th);
        foreach (var scale in new[] { 1.0, 0.85, 0.7, 0.55, 0.4 })
        {
            int w = Math.Max(2, (int)(tw * scale));
            int h = Math.Max(2, (int)(th * scale));
            var resized = Resize(src, w, h);
            foreach (var q in new[] { 92, 85, 78, 70, 60, 50, 40, 30, 20 })
            {
                var jpg = EncodeJpeg(resized, q);
                if (jpg.Length <= targetSize)
                {
                    var padded = new byte[targetSize];
                    Buffer.BlockCopy(jpg, 0, padded, 0, jpg.Length);
                    return padded;
                }
            }
        }
        throw new PatchException("The image could not be fitted into the boot wallpaper slot.");
    }

    public static int ReplaceWallpaper(byte[] data, BitmapSource image, List<BootJpegSlot> slots)
    {
        foreach (var slot in slots)
        {
            var rep = MakeBootJpeg(image, slot.Width, slot.Height, slot.Size);
            Buffer.BlockCopy(rep, 0, data, slot.Start, rep.Length);
        }
        return slots.Count;
    }
}
