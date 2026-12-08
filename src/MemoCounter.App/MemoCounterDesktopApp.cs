using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Messaging;
using MemoCounter.App.ViewModels;
using MemoCounter.Core.Data;
using MemoCounter.Core.Models;
using MemoCounter.Core.Services;
using static MemoCounter.App.App;

namespace MemoCounter.App;

public static class AppIconProvider
{
    private static byte[]? _cachedIcoBytes;
    private static ImageSource? _cachedWindowIcon;

    public static byte[] GetOrCreateIcoBytes()
    {
        if (_cachedIcoBytes != null) return _cachedIcoBytes;

        int[] sizes = new[] { 16, 32, 48, 64, 256 };
        byte[][] pngFrames = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
        {
            pngFrames[i] = RenderFluentIconPng(sizes[i]);
        }

        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);

        // ICONDIR header
        bw.Write((ushort)0); // Reserved
        bw.Write((ushort)1); // Type: 1 = ICO
        bw.Write((ushort)sizes.Length); // Image count

        int offset = 6 + (16 * sizes.Length);
        for (int i = 0; i < sizes.Length; i++)
        {
            int sz = sizes[i];
            byte[] png = pngFrames[i];
            bw.Write((byte)(sz >= 256 ? 0 : sz)); // Width
            bw.Write((byte)(sz >= 256 ? 0 : sz)); // Height
            bw.Write((byte)0); // ColorCount
            bw.Write((byte)0); // Reserved
            bw.Write((ushort)1); // Planes
            bw.Write((ushort)32); // BitCount
            bw.Write((uint)png.Length); // BytesInRes
            bw.Write((uint)offset); // ImageOffset
            offset += png.Length;
        }

        for (int i = 0; i < sizes.Length; i++)
        {
            bw.Write(pngFrames[i]);
        }

        bw.Flush();
        _cachedIcoBytes = ms.ToArray();
        return _cachedIcoBytes;
    }

    public static void EnsureIconFilesExist(string projectRoot)
    {
        try
        {
            byte[] ico = GetOrCreateIcoBytes();
            string appIco = Path.Combine(projectRoot, "app", "MemoCounter.ico");
            string assetsDir = Path.Combine(projectRoot, "src", "MemoCounter.App", "Assets");
            string assetsIco = Path.Combine(assetsDir, "MemoCounter.ico");

            Directory.CreateDirectory(Path.Combine(projectRoot, "app"));
            Directory.CreateDirectory(assetsDir);

            File.WriteAllBytes(appIco, ico);
            File.WriteAllBytes(assetsIco, ico);
        }
        catch
        {
        }
    }

    public static ImageSource? GetWindowIconSource()
    {
        if (_cachedWindowIcon != null) return _cachedWindowIcon;
        try
        {
            byte[] icoBytes = GetOrCreateIcoBytes();
            var ms = new MemoryStream(icoBytes);
            var decoder = new IconBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault() ?? decoder.Frames.FirstOrDefault();
            if (frame != null)
            {
                frame.Freeze();
                _cachedWindowIcon = frame;
            }
        }
        catch
        {
        }
        return _cachedWindowIcon;
    }

    public static System.Drawing.Icon GetTrayIcon(string projectRoot)
    {
        try
        {
            string appIco = Path.Combine(projectRoot, "app", "MemoCounter.ico");
            if (!File.Exists(appIco))
            {
                EnsureIconFilesExist(projectRoot);
            }
            if (File.Exists(appIco))
            {
                return new System.Drawing.Icon(appIco);
            }
            using var ms = new MemoryStream(GetOrCreateIcoBytes());
            return new System.Drawing.Icon(ms);
        }
        catch
        {
            return System.Drawing.SystemIcons.Application;
        }
    }

    private static byte[] RenderFluentIconPng(int size)
    {
        byte[] rgba = new byte[size * size * 4];
        float invSize = 1.0f / size;

        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) * invSize;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) * invSize;
                float r = 0f, g = 0f, b = 0f, a = 0f;

                // Folded top-right corner plane: nx - 0.64 + (0.30 - ny) = nx - ny - 0.34
                float foldCut = (nx - 0.65f) - (ny - 0.08f);

                // 1. Soft drop shadow under rounded warm-amber memo card
                float shadowDist = Math.Max(SdfRoundRect(nx, ny, 0.11f, 0.11f, 0.91f, 0.92f, 0.15f), foldCut - 0.02f);
                if (shadowDist < 0.04f)
                {
                    float sa = Clamp01((0.04f - shadowDist) / 0.06f) * 0.30f;
                    BlendPremul(ref r, ref g, ref b, ref a, 0.06f, 0.09f, 0.16f, sa);
                }

                // 2. Warm Amber / Gold Folded-Corner Memo Note Card (#FBBF24 -> #F59E0B) — NO "+1" badge or text!
                float rawCardDist = SdfRoundRect(nx, ny, 0.09f, 0.08f, 0.89f, 0.89f, 0.15f);
                float cardDist = Math.Max(rawCardDist, foldCut);
                float cardCov = Clamp01(0.5f - cardDist * size);
                if (cardCov > 0f)
                {
                    float grad = Clamp01((ny - 0.08f) / 0.81f);
                    // Warm golden-amber exterior gradient (#FDE047 -> #F59E0B)
                    float cr = Lerp(0.99f, 0.96f, grad);
                    float cg = Lerp(0.88f, 0.62f, grad);
                    float cb = Lerp(0.28f, 0.04f, grad);

                    // Soft warm paper inner inset (#FFFBEB -> #FEF3C7)
                    float innerDist = Math.Max(SdfRoundRect(nx, ny, 0.14f, 0.14f, 0.84f, 0.84f, 0.11f), foldCut + 0.03f);
                    float innerCov = Clamp01(0.5f - innerDist * size);
                    if (innerCov > 0f)
                    {
                        float pr = Lerp(1.00f, 0.99f, grad);
                        float pg = Lerp(0.98f, 0.93f, grad);
                        float pb = Lerp(0.90f, 0.72f, grad);
                        cr = Lerp(cr, pr, innerCov * 0.85f);
                        cg = Lerp(cg, pg, innerCov * 0.85f);
                        cb = Lerp(cb, pb, innerCov * 0.85f);
                    }

                    // Crisp amber border around memo card (#D97706)
                    float borderFactor = Clamp01(1.1f - Math.Abs(cardDist * size + 0.7f));
                    cr = Lerp(cr, 0.85f, borderFactor * 0.80f);
                    cg = Lerp(cg, 0.47f, borderFactor * 0.80f);
                    cb = Lerp(cb, 0.02f, borderFactor * 0.80f);

                    BlendPremul(ref r, ref g, ref b, ref a, cr, cg, cb, cardCov);

                    // 3. Folded top-right corner flap (#F59E0B / #FDE68A triangle with subtle shadow)
                    float flapLeft = 0.65f - nx;
                    float flapBot = ny - 0.32f;
                    float flapDiag = (nx - 0.65f) - (ny - 0.08f);
                    float flapDist = Math.Max(Math.Max(flapLeft, flapBot), flapDiag);
                    float flapCov = Clamp01(0.5f - flapDist * size) * cardCov;
                    if (flapCov > 0f)
                    {
                        BlendPremul(ref r, ref g, ref b, ref a, 0.96f, 0.62f, 0.04f, flapCov * 0.92f);
                    }

                    // 4. Minimalist geometric tally/checklist dots on the left of memo lines
                    float dot1 = SdfCircle(nx, ny, 0.26f, 0.35f, 0.048f);
                    float dot1Cov = Clamp01(0.5f - dot1 * size) * cardCov;
                    if (dot1Cov > 0f)
                    {
                        // Vibrant cyan-blue dot (#0284C7)
                        BlendPremul(ref r, ref g, ref b, ref a, 0.01f, 0.52f, 0.78f, dot1Cov);
                    }

                    float dot2 = SdfCircle(nx, ny, 0.26f, 0.50f, 0.048f);
                    float dot2Cov = Clamp01(0.5f - dot2 * size) * cardCov;
                    if (dot2Cov > 0f)
                    {
                        // Vibrant emerald dot (#10B981)
                        BlendPremul(ref r, ref g, ref b, ref a, 0.06f, 0.73f, 0.51f, dot2Cov);
                    }

                    float dot3 = SdfCircle(nx, ny, 0.26f, 0.65f, 0.048f);
                    float dot3Cov = Clamp01(0.5f - dot3 * size) * cardCov;
                    if (dot3Cov > 0f)
                    {
                        // Warm amber-orange dot (#D97706)
                        BlendPremul(ref r, ref g, ref b, ref a, 0.85f, 0.47f, 0.02f, dot3Cov);
                    }

                    // 5. Clean dark-slate horizontal memo lines (#1E293B)
                    float line1 = SdfRoundRect(nx, ny, 0.36f, 0.32f, 0.75f, 0.38f, 0.03f);
                    float line2 = SdfRoundRect(nx, ny, 0.36f, 0.47f, 0.71f, 0.53f, 0.03f);
                    float line3 = SdfRoundRect(nx, ny, 0.36f, 0.62f, 0.63f, 0.68f, 0.03f);
                    float lineDist = Math.Min(line1, Math.Min(line2, line3));
                    float lineCov = Clamp01(0.5f - lineDist * size) * cardCov;
                    if (lineCov > 0f)
                    {
                        BlendPremul(ref r, ref g, ref b, ref a, 0.12f, 0.16f, 0.23f, lineCov * 0.92f);
                    }

                    // 6. Sleek bottom counter progress bar motif (track + filled bar, zero text)
                    float trackDist = SdfRoundRect(nx, ny, 0.21f, 0.75f, 0.76f, 0.80f, 0.025f);
                    float trackCov = Clamp01(0.5f - trackDist * size) * cardCov;
                    if (trackCov > 0f)
                    {
                        BlendPremul(ref r, ref g, ref b, ref a, 0.78f, 0.58f, 0.12f, trackCov * 0.55f);
                    }

                    float fillDist = SdfRoundRect(nx, ny, 0.21f, 0.75f, 0.59f, 0.80f, 0.025f);
                    float fillCov = Clamp01(0.5f - fillDist * size) * cardCov;
                    if (fillCov > 0f)
                    {
                        BlendPremul(ref r, ref g, ref b, ref a, 0.15f, 0.39f, 0.92f, fillCov * 0.95f);
                    }
                }

                int idx = (y * size + x) * 4;
                if (a > 0.001f)
                {
                    rgba[idx + 0] = (byte)Math.Clamp((int)Math.Round((r / a) * 255f), 0, 255);
                    rgba[idx + 1] = (byte)Math.Clamp((int)Math.Round((g / a) * 255f), 0, 255);
                    rgba[idx + 2] = (byte)Math.Clamp((int)Math.Round((b / a) * 255f), 0, 255);
                    rgba[idx + 3] = (byte)Math.Clamp((int)Math.Round(a * 255f), 0, 255);
                }
            }
        }

        return EncodeRgbaToPng(rgba, size, size);
    }

    private static float SdfCircle(float px, float py, float cx, float cy, float radius)
    {
        float dx = px - cx;
        float dy = py - cy;
        return (float)Math.Sqrt(dx * dx + dy * dy) - radius;
    }

    private static float SdfRoundRect(float px, float py, float x0, float y0, float x1, float y1, float radius)
    {
        float cx = (x0 + x1) * 0.5f;
        float cy = (y0 + y1) * 0.5f;
        float hx = (x1 - x0) * 0.5f - radius;
        float hy = (y1 - y0) * 0.5f - radius;
        float dx = Math.Abs(px - cx) - hx;
        float dy = Math.Abs(py - cy) - hy;
        float ox = Math.Max(dx, 0f);
        float oy = Math.Max(dy, 0f);
        float outside = (float)Math.Sqrt(ox * ox + oy * oy);
        float inside = Math.Min(Math.Max(dx, dy), 0f);
        return outside + inside - radius;
    }

    private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static void BlendPremul(ref float dstR, ref float dstG, ref float dstB, ref float dstA, float srcR, float srcG, float srcB, float srcA)
    {
        float inv = 1.0f - srcA;
        dstR = srcR * srcA + dstR * inv;
        dstG = srcG * srcA + dstG * inv;
        dstB = srcB * srcA + dstB * inv;
        dstA = srcA + dstA * inv;
    }

    private static byte[] EncodeRgbaToPng(byte[] rgba, int width, int height)
    {
        using var ms = new MemoryStream();
        // PNG Signature
        ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);

        // IHDR
        byte[] ihdr = new byte[13];
        WriteBigEndianInt32(ihdr, 0, width);
        WriteBigEndianInt32(ihdr, 4, height);
        ihdr[8] = 8; // Bit depth
        ihdr[9] = 6; // Color type: RGBA
        ihdr[10] = 0;
        ihdr[11] = 0;
        ihdr[12] = 0;
        WritePngChunk(ms, "IHDR", ihdr);

        // Raw scanlines with filter byte 0
        byte[] raw = new byte[height * (width * 4 + 1)];
        int dst = 0;
        int src = 0;
        for (int y = 0; y < height; y++)
        {
            raw[dst++] = 0;
            Buffer.BlockCopy(rgba, src, raw, dst, width * 4);
            dst += width * 4;
            src += width * 4;
        }

        using var idatMs = new MemoryStream();
        using (var zlib = new ZLibStream(idatMs, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(raw, 0, raw.Length);
        }
        WritePngChunk(ms, "IDAT", idatMs.ToArray());
        WritePngChunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    private static void WritePngChunk(Stream stream, string type, byte[] data)
    {
        byte[] lenBytes = new byte[4];
        WriteBigEndianInt32(lenBytes, 0, data.Length);
        stream.Write(lenBytes, 0, 4);

        byte[] typeBytes = new byte[] { (byte)type[0], (byte)type[1], (byte)type[2], (byte)type[3] };
        stream.Write(typeBytes, 0, 4);
        if (data.Length > 0)
        {
            stream.Write(data, 0, data.Length);
        }

        uint crc = ComputeCrc32(typeBytes, data);
        byte[] crcBytes = new byte[4];
        WriteBigEndianInt32(crcBytes, 0, (int)crc);
        stream.Write(crcBytes, 0, 4);
    }

    private static void WriteBigEndianInt32(byte[] buf, int offset, int value)
    {
        buf[offset + 0] = (byte)((value >> 24) & 0xFF);
        buf[offset + 1] = (byte)((value >> 16) & 0xFF);
        buf[offset + 2] = (byte)((value >> 8) & 0xFF);
        buf[offset + 3] = (byte)(value & 0xFF);
    }

    private static uint ComputeCrc32(byte[] typeBytes, byte[] data)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < typeBytes.Length; i++)
            crc = UpdateCrcByte(crc, typeBytes[i]);
        for (int i = 0; i < data.Length; i++)
            crc = UpdateCrcByte(crc, data[i]);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint UpdateCrcByte(uint crc, byte b)
    {
        crc ^= b;
        for (int k = 0; k < 8; k++)
        {
            crc = (crc & 1) != 0 ? (0xEDB88320u ^ (crc >> 1)) : (crc >> 1);
        }
        return crc;
    }
}

internal static class Win11DwmHelper
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

    private const int DWMWCP_ROUND = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyWin11WindowStyle(Window window, bool useMica, bool isDark)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).EnsureHandle();
            if (hwnd == IntPtr.Zero) return;

            int roundPref = DWMWCP_ROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref roundPref, sizeof(int));

            int darkVal = isDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkVal, sizeof(int));
        }
        catch
        {
        }
    }
}

public static class ThemePalette
{
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int RegGetValueW(
        UIntPtr hkey,
        string lpSubKey,
        string lpValue,
        uint dwFlags,
        out uint pdwType,
        out uint pvData,
        ref uint pcbData);

    private static readonly UIntPtr HKEY_CURRENT_USER = new UIntPtr(0x80000001u);
    private const uint RRF_RT_REG_DWORD = 0x00000010u;

    public static bool IsSystemAppsLightTheme()
    {
        try
        {
            uint type;
            uint data;
            uint size = sizeof(uint);
            int res = RegGetValueW(
                HKEY_CURRENT_USER,
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme",
                RRF_RT_REG_DWORD,
                out type,
                out data,
                ref size);
            if (res == 0)
            {
                return data != 0;
            }
        }
        catch
        {
        }
        return true;
    }

    public static bool IsEffectiveDark(string? appTheme)
    {
        if (string.Equals(appTheme, "Dark", StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.Equals(appTheme, "Light", StringComparison.OrdinalIgnoreCase))
            return false;
        // "Follow System" or "System"
        return !IsSystemAppsLightTheme();
    }

    public static Color ParseHex(string hex)
    {
        return (Color)ColorConverter.ConvertFromString(hex);
    }

    public static SolidColorBrush BrushFromHex(string hex)
    {
        var brush = new SolidColorBrush(ParseHex(hex));
        brush.Freeze();
        return brush;
    }

    public static (SolidColorBrush Background, SolidColorBrush Header, SolidColorBrush Foreground, SolidColorBrush SubtleText, SolidColorBrush AccentBorder, SolidColorBrush InputBg) GetStickerBrushes(StickerColorTheme theme, bool isAppDark = false)
    {
        if (theme == StickerColorTheme.Charcoal || (theme == StickerColorTheme.SystemMica && isAppDark))
        {
            return (
                BrushFromHex("#1E222B"),
                BrushFromHex("#161920"),
                BrushFromHex("#F3F4F6"),
                BrushFromHex("#9CA3AF"),
                BrushFromHex("#374151"),
                BrushFromHex("#282D37"));
        }

        if (isAppDark)
        {
            return theme switch
            {
                StickerColorTheme.Yellow => (
                    BrushFromHex("#2E2A18"),
                    BrushFromHex("#3D361C"),
                    BrushFromHex("#FEF9C3"),
                    BrushFromHex("#FDE047"),
                    BrushFromHex("#CA8A04"),
                    BrushFromHex("#232012")),
                StickerColorTheme.Mint => (
                    BrushFromHex("#142E22"),
                    BrushFromHex("#193B2B"),
                    BrushFromHex("#DCFCE7"),
                    BrushFromHex("#86EFAC"),
                    BrushFromHex("#16A34A"),
                    BrushFromHex("#0F231A")),
                StickerColorTheme.Sky => (
                    BrushFromHex("#13283C"),
                    BrushFromHex("#18344E"),
                    BrushFromHex("#E0F2FE"),
                    BrushFromHex("#7DD3FC"),
                    BrushFromHex("#0284C7"),
                    BrushFromHex("#0E1E2E")),
                StickerColorTheme.Lavender => (
                    BrushFromHex("#271A38"),
                    BrushFromHex("#33224A"),
                    BrushFromHex("#F3E8FF"),
                    BrushFromHex("#D8B4FE"),
                    BrushFromHex("#9333EA"),
                    BrushFromHex("#1D132B")),
                StickerColorTheme.Coral => (
                    BrushFromHex("#361920"),
                    BrushFromHex("#472029"),
                    BrushFromHex("#FFE4E6"),
                    BrushFromHex("#FDA4AF"),
                    BrushFromHex("#E11D48"),
                    BrushFromHex("#281217")),
                _ => (
                    BrushFromHex("#1E222B"),
                    BrushFromHex("#161920"),
                    BrushFromHex("#F3F4F6"),
                    BrushFromHex("#9CA3AF"),
                    BrushFromHex("#374151"),
                    BrushFromHex("#282D37"))
            };
        }

        return theme switch
        {
            StickerColorTheme.Yellow => (
                BrushFromHex("#FFFBEB"),
                BrushFromHex("#FEF08A"),
                BrushFromHex("#1F2937"),
                BrushFromHex("#57534E"),
                BrushFromHex("#FACC15"),
                BrushFromHex("#FFFFFF")),
            StickerColorTheme.Mint => (
                BrushFromHex("#F0FDF4"),
                BrushFromHex("#BBF7D0"),
                BrushFromHex("#143321"),
                BrushFromHex("#2E6344"),
                BrushFromHex("#4ADE80"),
                BrushFromHex("#FFFFFF")),
            StickerColorTheme.Sky => (
                BrushFromHex("#F0F9FF"),
                BrushFromHex("#BAE6FD"),
                BrushFromHex("#0F2942"),
                BrushFromHex("#2B5B84"),
                BrushFromHex("#38BDF8"),
                BrushFromHex("#FFFFFF")),
            StickerColorTheme.Lavender => (
                BrushFromHex("#FAF5FF"),
                BrushFromHex("#E9D5FF"),
                BrushFromHex("#2E104B"),
                BrushFromHex("#5B3482"),
                BrushFromHex("#C084FC"),
                BrushFromHex("#FFFFFF")),
            StickerColorTheme.Coral => (
                BrushFromHex("#FFF1F2"),
                BrushFromHex("#FECDD3"),
                BrushFromHex("#45121B"),
                BrushFromHex("#7D323F"),
                BrushFromHex("#FB7185"),
                BrushFromHex("#FFFFFF")),
            StickerColorTheme.SystemMica => (
                BrushFromHex("#F8FAFC"),
                BrushFromHex("#E2E8F0"),
                BrushFromHex("#0F172A"),
                BrushFromHex("#475569"),
                BrushFromHex("#94A3B8"),
                BrushFromHex("#FFFFFF")),
            _ => (
                BrushFromHex("#FFFBEB"),
                BrushFromHex("#FEF08A"),
                BrushFromHex("#1F2937"),
                BrushFromHex("#57534E"),
                BrushFromHex("#FACC15"),
                BrushFromHex("#FFFFFF"))
        };
    }
}

public sealed class DesktopWindowManager :
    IRecipient<OpenStickyNoteMessage>,
    IRecipient<CloseStickyNoteMessage>,
    IRecipient<CounterUpdatedMessage>,
    IRecipient<CounterDeletedMessage>,
    IRecipient<AppSettingsChangedMessage>
{
    private readonly CounterService _counterService;
    private AppSettings _settings;
    private readonly Dictionary<Guid, StickyNoteDesktopWindow> _stickyWindows = new();
    private readonly HashSet<Guid> _deletedCounters = new();

    public DesktopWindowManager(CounterService counterService, AppSettings settings)
    {
        _counterService = counterService;
        _settings = settings;
        WeakReferenceMessenger.Default.RegisterAll(this);
    }

    public IReadOnlyDictionary<Guid, StickyNoteDesktopWindow> OpenWindows => _stickyWindows;

    public StickyNoteDesktopWindow OpenOrFocusStickyNote(CounterCardViewModel cardVm)
    {
        if (_stickyWindows.TryGetValue(cardVm.Id, out var existing))
        {
            existing.Topmost = cardVm.IsAlwaysOnTop;
            existing.Show();
            existing.Activate();
            return existing;
        }

        var stickyVm = new StickyNoteViewModel(cardVm, _settings.StickyNoteOpacity);
        var win = new StickyNoteDesktopWindow(stickyVm);

        win.Closed += async (_, _) =>
        {
            _stickyWindows.Remove(cardVm.Id);
            if (_deletedCounters.Remove(cardVm.Id))
            {
                return;
            }
            cardVm.Item.IsStickyWindowOpen = false;
            cardVm.Item.StickyWindowX = win.Left;
            cardVm.Item.StickyWindowY = win.Top;
            cardVm.Item.StickyWindowWidth = win.Width;
            cardVm.Item.StickyWindowHeight = win.Height;
            await _counterService.UpdateCounterAsync(cardVm.Item);
        };

        _stickyWindows[cardVm.Id] = win;
        cardVm.IsStickyWindowOpen = true;
        _ = cardVm.SaveMetadataAsync();

        win.Show();
        win.Activate();
        return win;
    }

    public void CloseStickyNote(Guid counterId)
    {
        if (_stickyWindows.Remove(counterId, out var win))
        {
            try { win.Close(); } catch { }
        }
    }

    public void CloseAllStickyNotes()
    {
        foreach (var id in _stickyWindows.Keys.ToList())
        {
            CloseStickyNote(id);
        }
    }

    public void RestoreOpenStickyNotes(IEnumerable<CounterCardViewModel> counters)
    {
        foreach (var counter in counters.Where(c => !c.IsArchived && c.IsStickyWindowOpen))
        {
            OpenOrFocusStickyNote(counter);
        }
    }

    public void Receive(OpenStickyNoteMessage message) => OpenOrFocusStickyNote(message.Value);
    public void Receive(CloseStickyNoteMessage message) => CloseStickyNote(message.Value);

    public void Receive(CounterUpdatedMessage message)
    {
        if (_stickyWindows.TryGetValue(message.Value.Id, out var win))
        {
            win.Topmost = message.Value.IsAlwaysOnTop;
            win.RefreshThemeAndState();
        }
    }

    public void Receive(CounterDeletedMessage message)
    {
        _deletedCounters.Add(message.Value);
        CloseStickyNote(message.Value);
    }

    public void Receive(AppSettingsChangedMessage message)
    {
        _settings = message.Value;
        foreach (var win in _stickyWindows.Values.ToList())
        {
            win.Opacity = _settings.StickyNoteOpacity;
            win.RefreshThemeAndState();
        }
    }
}

public sealed class DesktopTrayAndHotkeyService :
    IRecipient<CounterUpdatedMessage>,
    IRecipient<CounterDeletedMessage>,
    IRecipient<AppSettingsChangedMessage>,
    IDisposable
{
    public const int WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_WIN = 0x0008;
    private const uint MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly CounterService _counterService;
    private readonly DesktopWindowManager _windowManager;
    private AppSettings _settings;
    private IntPtr _hwnd = IntPtr.Zero;
    private HwndSource? _hwndSource;
    private int _nextHotkeyId = 9000;
    private readonly Dictionary<int, Guid> _hotkeyToCounter = new();
    private readonly Dictionary<Guid, int> _counterToHotkey = new();
    private System.Windows.Forms.NotifyIcon? _notifyIcon;

    public DesktopTrayAndHotkeyService(CounterService counterService, DesktopWindowManager windowManager, AppSettings settings)
    {
        _counterService = counterService;
        _windowManager = windowManager;
        _settings = settings;
        WeakReferenceMessenger.Default.RegisterAll(this);
    }

    public async Task InitializeAsync(Window mainWindow)
    {
        _hwnd = new WindowInteropHelper(mainWindow).EnsureHandle();
        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(WndProc);

        InitializeTrayIcon();
        await RefreshHotkeysAsync();
    }

    private void InitializeTrayIcon()
    {
        try
        {
            if (!_settings.EnableSystemTrayIcon) return;

            _notifyIcon = new System.Windows.Forms.NotifyIcon
            {
                Text = T("MemoCounter — Sticky Counters & Notepad"),
                Icon = AppIconProvider.GetTrayIcon(App.CurrentApp.ProjectRootPath),
                Visible = true
            };

            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add(T("Open MemoCounter Dashboard"), null, (_, _) => App.CurrentApp.ShowMainWindow());
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add(T("Exit MemoCounter"), null, (_, _) => App.CurrentApp.ExitApplication());

            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.DoubleClick += (_, _) => App.CurrentApp.ShowMainWindow();
        }
        catch
        {
        }
    }

    public void ShowBalloonNotification(string title, string message)
    {
        try
        {
            if (_notifyIcon != null && _notifyIcon.Visible)
            {
                _notifyIcon.ShowBalloonTip(4000, title, message, System.Windows.Forms.ToolTipIcon.Info);
            }
        }
        catch
        {
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (_hotkeyToCounter.TryGetValue(id, out var counterId))
            {
                handled = true;
                _ = TriggerQuickIncrementAsync(counterId);
            }
        }
        return IntPtr.Zero;
    }

    private async Task TriggerQuickIncrementAsync(Guid counterId)
    {
        var counter = await _counterService.GetCounterAsync(counterId);
        if (counter == null) return;
        int delta = Math.Abs(counter.DefaultStep == 0 ? 1 : counter.DefaultStep);
        var res = await _counterService.ApplyStepAsync(counterId, delta, "Global hotkey (+" + delta + ")");
        WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(res.Counter, res));
    }

    public async Task RefreshHotkeysAsync()
    {
        UnregisterAllHotkeys();
        if (!_settings.EnableGlobalHotkeys || _hwnd == IntPtr.Zero) return;

        var counters = await _counterService.GetCountersAsync(includeArchived: false);
        foreach (var c in counters)
        {
            if (!string.IsNullOrWhiteSpace(c.QuickIncrementHotkey))
            {
                TryRegisterCounterHotkey(c.Id, c.QuickIncrementHotkey!);
            }
        }
    }

    public bool TryRegisterCounterHotkey(Guid counterId, string expr)
    {
        if (_hwnd == IntPtr.Zero || !_settings.EnableGlobalHotkeys) return false;
        UnregisterCounterHotkey(counterId);
        if (!TryParseHotkey(expr, out uint mods, out uint vk)) return false;

        int newId = Interlocked.Increment(ref _nextHotkeyId);
        if (RegisterHotKey(_hwnd, newId, mods | MOD_NOREPEAT, vk))
        {
            _hotkeyToCounter[newId] = counterId;
            _counterToHotkey[counterId] = newId;
            return true;
        }
        return false;
    }

    private void UnregisterCounterHotkey(Guid counterId)
    {
        if (_counterToHotkey.Remove(counterId, out int oldId))
        {
            UnregisterHotKey(_hwnd, oldId);
            _hotkeyToCounter.Remove(oldId);
        }
    }

    public void UnregisterAllHotkeys()
    {
        if (_hwnd != IntPtr.Zero)
        {
            foreach (var id in _hotkeyToCounter.Keys)
            {
                UnregisterHotKey(_hwnd, id);
            }
        }
        _hotkeyToCounter.Clear();
        _counterToHotkey.Clear();
    }

    public static bool TryParseHotkey(string expression, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;
        if (string.IsNullOrWhiteSpace(expression)) return false;

        foreach (var raw in expression.Split('+', StringSplitOptions.RemoveEmptyEntries))
        {
            var token = raw.Trim().ToUpperInvariant();
            switch (token)
            {
                case "CTRL":
                case "CONTROL": modifiers |= MOD_CONTROL; break;
                case "ALT": modifiers |= MOD_ALT; break;
                case "SHIFT": modifiers |= MOD_SHIFT; break;
                case "WIN":
                case "WINDOWS": modifiers |= MOD_WIN; break;
                case "UP": virtualKey = 0x26; break;
                case "DOWN": virtualKey = 0x28; break;
                case "LEFT": virtualKey = 0x25; break;
                case "RIGHT": virtualKey = 0x27; break;
                case "SPACE": virtualKey = 0x20; break;
                default:
                    if (token.Length == 1 && char.IsLetterOrDigit(token[0]))
                        virtualKey = token[0];
                    else if (token.StartsWith("F", StringComparison.Ordinal) && int.TryParse(token[1..], out int f) && f is >= 1 and <= 12)
                        virtualKey = (uint)(0x70 + f - 1);
                    break;
            }
        }
        return modifiers != 0 && virtualKey != 0;
    }

    public void Receive(CounterUpdatedMessage message)
    {
        UnregisterCounterHotkey(message.Value.Id);
        if (!message.Value.IsArchived && !string.IsNullOrWhiteSpace(message.Value.QuickIncrementHotkey))
        {
            TryRegisterCounterHotkey(message.Value.Id, message.Value.QuickIncrementHotkey!);
        }
    }

    public void Receive(CounterDeletedMessage message) => UnregisterCounterHotkey(message.Value);

    public void Receive(AppSettingsChangedMessage message)
    {
        _settings = message.Value;
        if (_notifyIcon != null)
        {
            _notifyIcon.Visible = _settings.EnableSystemTrayIcon;
        }
        _ = RefreshHotkeysAsync();
    }

    public void Dispose()
    {
        UnregisterAllHotkeys();
        if (_notifyIcon != null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
    }
}

public sealed class StickyNoteDesktopWindow : Window
{
    public StickyNoteViewModel ViewModel { get; }
    private readonly Border _outerBorder;
    private readonly Border _headerBorder;
    private readonly Border _footerBorder;
    private readonly TextBlock _titleText;
    private readonly TextBlock _countText;
    private readonly TextBlock _goalText;
    private readonly TextBlock _statusLogText;
    private readonly ProgressBar _progressBar;
    private readonly TextBox _notepadBox;
    private readonly TextBox _stepMemoBox;
    private readonly Button _pinBtn;

    public StickyNoteDesktopWindow(StickyNoteViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;

        Title = $"{viewModel.Counter.Title} — MemoCounter";
        Icon = AppIconProvider.GetWindowIconSource();
        Width = Math.Max(390, viewModel.Counter.Item.StickyWindowWidth);
        Height = Math.Max(250, viewModel.Counter.Item.StickyWindowHeight);
        MinWidth = 340;
        MinHeight = 220;

        if (viewModel.Counter.Item.StickyWindowX.HasValue && viewModel.Counter.Item.StickyWindowY.HasValue)
        {
            Left = viewModel.Counter.Item.StickyWindowX.Value;
            Top = viewModel.Counter.Item.StickyWindowY.Value;
            WindowStartupLocation = WindowStartupLocation.Manual;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        Topmost = viewModel.Counter.IsAlwaysOnTop;
        Opacity = viewModel.Opacity;

        _outerBorder = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(0)
        };

        // 3-Part Card Structure: Top Header + Middle Split (Left Counter / Right Memo) + Bottom Goal/Status Bar
        var rootGrid = new Grid();
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1. Top Header
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 2. Middle Split
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3. Bottom Bar

        // 1. Top Header (draggable)
        _headerBorder = new Border
        {
            CornerRadius = new CornerRadius(9, 9, 0, 0),
            Padding = new Thickness(12, 7, 8, 7),
            Cursor = Cursors.SizeAll
        };
        _headerBorder.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        };

        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _titleText = new TextBlock
        {
            FontWeight = FontWeights.Bold,
            FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        headerGrid.Children.Add(_titleText);

        var headerBtns = new StackPanel { Orientation = Orientation.Horizontal };

        var colorBtn = CreateIconButton("🎨", T("Cycle Sticky Color Theme"), async () =>
        {
            await ViewModel.Counter.CycleColorThemeAsync();
            RefreshThemeAndState();
        });
        headerBtns.Children.Add(colorBtn);

        _pinBtn = CreateIconButton(ViewModel.Counter.IsAlwaysOnTop ? "📌" : "📍", T("Toggle Always-on-Top"), async () =>
        {
            await ViewModel.Counter.ToggleAlwaysOnTopAsync();
            Topmost = ViewModel.Counter.IsAlwaysOnTop;
            RefreshThemeAndState();
        });
        headerBtns.Children.Add(_pinBtn);

        var deleteBtn = CreateIconButton("🗑", T("Delete counter"), async () =>
        {
            await ViewModel.Counter.DeleteCardAsync();
        });
        headerBtns.Children.Add(deleteBtn);

        var closeBtn = CreateIconButton("✕", T("Dock back to Dashboard"), async () =>
        {
            await ViewModel.CloseStickerCommand.ExecuteAsync(null);
        });
        headerBtns.Children.Add(closeBtn);

        Grid.SetColumn(headerBtns, 1);
        headerGrid.Children.Add(headerBtns);
        _headerBorder.Child = headerGrid;
        rootGrid.Children.Add(_headerBorder);

        // 2. Middle Split (Left Panel = Counter, Right Panel = Memo)
        var middleGrid = new Grid { Margin = new Thickness(12, 10, 12, 10) };
        middleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
        middleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left Panel (Counter)
        var leftStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };

        _countText = new TextBlock
        {
            FontSize = 38,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 6)
        };
        leftStack.Children.Add(_countText);

        var stepBtnsGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        stepBtnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stepBtnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var decBtn = new Button
        {
            Content = "−",
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            Height = 36,
            Margin = new Thickness(0, 0, 3, 0),
            Cursor = Cursors.Hand,
            ToolTip = T("Decrement")
        };
        decBtn.Click += async (_, _) =>
        {
            ViewModel.Counter.PendingStepMemo = _stepMemoBox!.Text;
            await ViewModel.Counter.DecrementAsync();
            _stepMemoBox.Text = string.Empty;
            RefreshThemeAndState();
        };
        stepBtnsGrid.Children.Add(decBtn);

        var incBtn = new Button
        {
            Content = "+",
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            Height = 36,
            Margin = new Thickness(3, 0, 0, 0),
            Cursor = Cursors.Hand,
            ToolTip = T("Increment")
        };
        incBtn.Click += async (_, _) =>
        {
            ViewModel.Counter.PendingStepMemo = _stepMemoBox!.Text;
            await ViewModel.Counter.IncrementAsync();
            _stepMemoBox.Text = string.Empty;
            RefreshThemeAndState();
        };
        Grid.SetColumn(incBtn, 1);
        stepBtnsGrid.Children.Add(incBtn);
        leftStack.Children.Add(stepBtnsGrid);

        var subBtnsGrid = new Grid();
        subBtnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        subBtnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var undoBtn = new Button
        {
            Content = T("↶ Undo"),
            ToolTip = T("Undo Last Step"),
            FontSize = 11,
            Height = 26,
            Margin = new Thickness(0, 0, 3, 0),
            Cursor = Cursors.Hand
        };
        undoBtn.Click += async (_, _) =>
        {
            await ViewModel.Counter.UndoLastStepAsync();
            RefreshThemeAndState();
        };
        subBtnsGrid.Children.Add(undoBtn);

        var resetBtn = new Button
        {
            Content = T("↺ Reset"),
            ToolTip = T("Reset Counter"),
            FontSize = 11,
            Height = 26,
            Margin = new Thickness(3, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        resetBtn.Click += async (_, _) =>
        {
            ViewModel.Counter.PendingStepMemo = _stepMemoBox!.Text;
            await ViewModel.Counter.ResetCounterAsync();
            _stepMemoBox.Text = string.Empty;
            RefreshThemeAndState();
        };
        Grid.SetColumn(resetBtn, 1);
        subBtnsGrid.Children.Add(resetBtn);
        leftStack.Children.Add(subBtnsGrid);

        middleGrid.Children.Add(leftStack);

        // Right Panel (Memo)
        var rightGrid = new Grid();
        rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        rightGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _notepadBox = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontSize = 12.5,
            Padding = new Thickness(7, 5, 7, 5),
            Text = ViewModel.Counter.NotepadContent,
            ToolTip = T("Counter Memo / Notepad (saves automatically)")
        };
        _notepadBox.TextChanged += (_, _) =>
        {
            ViewModel.Counter.NotepadContent = _notepadBox.Text;
        };
        _notepadBox.LostFocus += async (_, _) =>
        {
            ViewModel.Counter.NotepadContent = _notepadBox.Text;
            await ViewModel.Counter.SaveNotepadAsync();
        };
        rightGrid.Children.Add(_notepadBox);

        _stepMemoBox = new TextBox
        {
            Margin = new Thickness(0, 5, 0, 0),
            Padding = new Thickness(6, 3, 6, 3),
            FontSize = 11.5,
            Visibility = App.CurrentApp.Settings.StepMemoBehavior == StepMemoBehavior.NoStepMemoByDefault
                ? Visibility.Collapsed
                : Visibility.Visible,
            ToolTip = T("Optional step note for next +/- (press Enter to save to latest step)")
        };
        _stepMemoBox.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(_stepMemoBox.Text))
            {
                ViewModel.Counter.PendingStepMemo = _stepMemoBox.Text;
                await ViewModel.Counter.CommitInlineStepMemoAsync();
                _stepMemoBox.Text = string.Empty;
                RefreshThemeAndState();
            }
        };
        Grid.SetRow(_stepMemoBox, 1);
        rightGrid.Children.Add(_stepMemoBox);

        Grid.SetColumn(rightGrid, 1);
        middleGrid.Children.Add(rightGrid);

        Grid.SetRow(middleGrid, 1);
        rootGrid.Children.Add(middleGrid);

        // 3. Bottom Bar (Goal & Status Info)
        _footerBorder = new Border
        {
            CornerRadius = new CornerRadius(0, 0, 9, 9),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 6, 12, 7)
        };
        var footerStack = new StackPanel();

        var footerInfoGrid = new Grid();
        footerInfoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footerInfoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _goalText = new TextBlock
        {
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        footerInfoGrid.Children.Add(_goalText);

        _statusLogText = new TextBlock
        {
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(10, 0, 0, 0)
        };
        Grid.SetColumn(_statusLogText, 1);
        footerInfoGrid.Children.Add(_statusLogText);
        footerStack.Children.Add(footerInfoGrid);

        _progressBar = new ProgressBar
        {
            Height = 4,
            Minimum = 0,
            Maximum = 100,
            Margin = new Thickness(0, 4, 0, 0)
        };
        footerStack.Children.Add(_progressBar);

        _footerBorder.Child = footerStack;
        Grid.SetRow(_footerBorder, 2);
        rootGrid.Children.Add(_footerBorder);

        _outerBorder.Child = rootGrid;
        Content = _outerBorder;

        Loaded += (_, _) =>
        {
            RefreshThemeAndState();
        };
    }

    private static Button CreateIconButton(string text, string tooltip, Func<Task> onClick)
    {
        var btn = new Button
        {
            Content = text,
            ToolTip = tooltip,
            Width = 26,
            Height = 24,
            Margin = new Thickness(2, 0, 0, 0),
            FontSize = 12,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btn.Click += async (_, _) => await onClick();
        return btn;
    }

    public void RefreshThemeAndState()
    {
        var c = ViewModel.Counter;
        bool isAppDark = ThemePalette.IsEffectiveDark(App.CurrentApp?.Settings?.AppTheme);
        var (bg, header, fg, subtle, border, inputBg) = ThemePalette.GetStickerBrushes(c.ColorTheme, isAppDark);

        Win11DwmHelper.ApplyWin11WindowStyle(this, useMica: false, isDark: isAppDark || c.ColorTheme == StickerColorTheme.Charcoal);

        _outerBorder.Background = bg;
        _outerBorder.BorderBrush = border;
        _headerBorder.Background = header;
        _footerBorder.BorderBrush = border;
        _footerBorder.Background = header;

        _titleText.Text = string.IsNullOrWhiteSpace(c.CategoryTag) ? c.Title : $"{c.Title}  [{c.CategoryTag}]";
        _titleText.Foreground = fg;
        _countText.Text = c.CurrentValue.ToString(CultureInfo.InvariantCulture);
        _countText.Foreground = fg;

        _notepadBox.Background = inputBg;
        _notepadBox.Foreground = fg;
        _notepadBox.BorderBrush = border;

        _stepMemoBox.Background = inputBg;
        _stepMemoBox.Foreground = fg;
        _stepMemoBox.BorderBrush = border;
        _stepMemoBox.Visibility = App.CurrentApp.Settings.StepMemoBehavior == StepMemoBehavior.NoStepMemoByDefault
            ? Visibility.Collapsed
            : Visibility.Visible;

        _goalText.Text = $"🎯 {c.TargetSummaryText}";
        _goalText.Foreground = fg;

        _statusLogText.Text = c.LatestLogSummaryText;
        _statusLogText.Foreground = subtle;

        _progressBar.Visibility = c.HasTarget ? Visibility.Visible : Visibility.Collapsed;
        _progressBar.Value = c.ProgressPercentage;

        _pinBtn.Content = c.IsAlwaysOnTop ? "📌" : "📍";
        if (!_notepadBox.IsKeyboardFocused)
        {
            _notepadBox.Text = c.NotepadContent;
        }
    }
}

public sealed class MainDashboardWindow : Window,
    IRecipient<CounterUpdatedMessage>,
    IRecipient<CounterDeletedMessage>,
    IRecipient<AppSettingsChangedMessage>
{
    public MainViewModel ViewModel { get; }
    public SettingsViewModel SettingsVm { get; }

    private readonly ColumnDefinition _navColumn;
    private readonly Border _navBorder;
    private readonly StackPanel _brandStack;
    private readonly StackPanel _navButtonsStack;
    private readonly TextBlock _brandTitle;
    private readonly TextBlock _brandSubtitle;
    private readonly Button _sidebarToggleBtn;

    private readonly Border _topCommandBorder;
    private readonly TextBox _newTitleBox;
    private readonly TextBlock _newTitleWatermark;
    private readonly TextBox _newMemoBox;
    private readonly TextBlock _newMemoWatermark;
    private readonly ComboBox _singleFilterCombo;

    private readonly WrapPanel _cardsWrapPanel;
    private readonly Border _detailDrawerBorder;
    private readonly StackPanel _detailContentStack;
    private readonly ScrollViewer _cardsScrollViewer;
    private readonly ScrollViewer _settingsScrollViewer;
    private bool _isUpdatingUi;

    public MainDashboardWindow(MainViewModel viewModel, SettingsViewModel settingsVm)
    {
        ViewModel = viewModel;
        SettingsVm = settingsVm;
        DataContext = viewModel;
        ViewModel.ConfirmDeleteAsync = title => Task.FromResult(MessageBox.Show(
            this,
            T("Delete '{0}' and all of its history? This cannot be undone.", title),
            T("Delete counter"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning) == MessageBoxResult.Yes);

        Title = T("MemoCounter — Windows 11 Sticky Counter & Notepad");
        Icon = AppIconProvider.GetWindowIconSource();
        Width = 1240;
        Height = 780;
        MinWidth = 860;
        MinHeight = 540;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var rootGrid = new Grid();
        _navColumn = new ColumnDefinition { Width = new GridLength(226) }; // Left Hideable Sidebar (226px expanded, 42px collapsed rail)
        rootGrid.ColumnDefinitions.Add(_navColumn);
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Center Content
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Right Detail SplitView

        // 1. Left Navigation Rail (Single sidebar toggle button in top header, no bottom theme dropdown)
        _navBorder = new Border
        {
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(12, 14, 10, 14)
        };

        var navDock = new DockPanel { LastChildFill = false };

        var brandHeaderGrid = new Grid { Margin = new Thickness(2, 0, 0, 16) };
        brandHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        brandHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _brandStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var brandIcon = new Image
        {
            Source = AppIconProvider.GetWindowIconSource(),
            Width = 20,
            Height = 20,
            Margin = new Thickness(0, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        titleRow.Children.Add(brandIcon);
        _brandTitle = new TextBlock
        {
            Text = "MemoCounter",
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleRow.Children.Add(_brandTitle);
        _brandStack.Children.Add(titleRow);

        _brandSubtitle = new TextBlock
        {
            Text = T("Counters & Sticky Memos"),
            FontSize = 11.5,
            Margin = new Thickness(0, 3, 0, 0)
        };
        _brandStack.Children.Add(_brandSubtitle);
        brandHeaderGrid.Children.Add(_brandStack);

        // ONLY ONE button in the entire app to control Sidebar visibility (sits in the sidebar header)
        _sidebarToggleBtn = new Button
        {
            Content = "◀",
            ToolTip = T("Hide Left Sidebar"),
            Width = 30,
            Height = 30,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Right,
            Cursor = Cursors.Hand
        };
        _sidebarToggleBtn.Click += (_, _) => ToggleSidebar();
        Grid.SetColumn(_sidebarToggleBtn, 1);
        brandHeaderGrid.Children.Add(_sidebarToggleBtn);

        DockPanel.SetDock(brandHeaderGrid, Dock.Top);
        navDock.Children.Add(brandHeaderGrid);

        _navButtonsStack = new StackPanel();
        _navButtonsStack.Children.Add(CreateNavButton("📊  All Counters", "All"));
        _navButtonsStack.Children.Add(CreateNavButton("📌  Pinned Counters", "Pinned"));
        _navButtonsStack.Children.Add(CreateNavButton("🔔  Urgent / Due", "Urgent / Due"));
        _navButtonsStack.Children.Add(CreateNavButton("🗄️  Archived", "Archived"));
        _navButtonsStack.Children.Add(new Separator { Margin = new Thickness(0, 10, 0, 10) });
        _navButtonsStack.Children.Add(CreateNavButton("⚙️  Settings & Export", "Settings"));
        DockPanel.SetDock(_navButtonsStack, Dock.Top);
        navDock.Children.Add(_navButtonsStack);

        _navBorder.Child = navDock;
        rootGrid.Children.Add(_navBorder);

        // 2. Center Area: ONE Simple Top Bar (NO sidebar toggle button here) + Cards Grid
        var centerGrid = new Grid();
        centerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Single Clean Top Bar
        centerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Main Content

        _topCommandBorder = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(16, 10, 16, 10)
        };

        var topBarGrid = new Grid();
        topBarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) }); // 1. New Counter Title
        topBarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) }); // 2. Initial Memo
        topBarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // 3. + Add Button
        topBarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) }); // 4. Single Filter Dropdown

        // (1) New Counter Title Input with watermark "New counter name..."
        var (titleHost, titleBox, titleWatermark) = CreateWatermarkedTextBox(T("New counter name..."), T("New Counter Title"));
        _newTitleBox = titleBox;
        _newTitleWatermark = titleWatermark;
        titleHost.Margin = new Thickness(0, 0, 8, 0);
        _newTitleBox.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter) await ExecuteQuickAddCounterAsync();
        };
        Grid.SetColumn(titleHost, 0);
        topBarGrid.Children.Add(titleHost);

        // (2) Initial Memo Input with watermark "What are you counting for? (Memo)..."
        var (memoHost, memoBox, memoWatermark) = CreateWatermarkedTextBox(T("What are you counting for? (Memo)..."), T("Initial Memo / Note for this counter"));
        _newMemoBox = memoBox;
        _newMemoWatermark = memoWatermark;
        memoHost.Margin = new Thickness(0, 0, 8, 0);
        _newMemoBox.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter) await ExecuteQuickAddCounterAsync();
        };
        Grid.SetColumn(memoHost, 1);
        topBarGrid.Children.Add(memoHost);

        // (3) Confirm "+ Add" Button
        var addCounterBtn = new Button
        {
            Content = T("+ Add"),
            ToolTip = T("Create counter with title and memo"),
            Height = 34,
            Padding = new Thickness(16, 0, 16, 0),
            Margin = new Thickness(0, 0, 12, 0),
            FontWeight = FontWeights.SemiBold,
            FontSize = 13,
            Background = ThemePalette.BrushFromHex("#2563EB"),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        addCounterBtn.Click += async (_, _) => await ExecuteQuickAddCounterAsync();
        Grid.SetColumn(addCounterBtn, 2);
        topBarGrid.Children.Add(addCounterBtn);

        // (4) Single Filter Dropdown (ComboBox) on the right — always black text (#111827) on white background
        _singleFilterCombo = new ComboBox
        {
            Height = 34,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(10, 4, 10, 4),
            FontSize = 12.5,
            SelectedValuePath = nameof(ComboOption.Value),
            DisplayMemberPath = nameof(ComboOption.Label),
            ToolTip = T("Filter counters (All Counters, Pinned Counters, Urgent / Due, Archived, or Category)")
        };
        StyleComboBoxWithBlackText(_singleFilterCombo);
        _singleFilterCombo.SelectionChanged += (_, _) =>
        {
            if (!_isUpdatingUi && _singleFilterCombo.SelectedValue is string selectedFilter)
            {
                ViewModel.SelectedFilterOption = selectedFilter;
                _settingsScrollViewer!.Visibility = Visibility.Collapsed;
                _cardsScrollViewer!.Visibility = Visibility.Visible;
                RebuildCardsGrid();
                RebuildDetailDrawer();
            }
        };
        Grid.SetColumn(_singleFilterCombo, 3);
        topBarGrid.Children.Add(_singleFilterCombo);

        _topCommandBorder.Child = topBarGrid;
        centerGrid.Children.Add(_topCommandBorder);

        // Cards ScrollViewer
        _cardsScrollViewer = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(16)
        };
        _cardsWrapPanel = new WrapPanel { Orientation = Orientation.Horizontal };
        _cardsScrollViewer.Content = _cardsWrapPanel;
        Grid.SetRow(_cardsScrollViewer, 1);
        centerGrid.Children.Add(_cardsScrollViewer);

        // Settings Page ScrollViewer
        _settingsScrollViewer = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(24),
            Visibility = Visibility.Collapsed
        };
        _settingsScrollViewer.Content = BuildSettingsPanel();
        Grid.SetRow(_settingsScrollViewer, 1);
        centerGrid.Children.Add(_settingsScrollViewer);

        Grid.SetColumn(centerGrid, 1);
        rootGrid.Children.Add(centerGrid);

        // 3. Optional Right-hand Detail & History Drawer (opened via ⚙ button on a card)
        _detailDrawerBorder = new Border
        {
            Width = 360,
            BorderThickness = new Thickness(1, 0, 0, 0),
            Visibility = Visibility.Collapsed
        };
        var detailScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16) };
        _detailContentStack = new StackPanel();
        detailScroll.Content = _detailContentStack;
        _detailDrawerBorder.Child = detailScroll;

        Grid.SetColumn(_detailDrawerBorder, 2);
        rootGrid.Children.Add(_detailDrawerBorder);

        Content = rootGrid;

        WeakReferenceMessenger.Default.RegisterAll(this);

        // Populate filter dropdown, theme, and cards immediately upon construction as well as on Loaded
        SyncFilterCombo();
        ApplyCurrentTheme();
        RebuildCardsGrid();
        RebuildDetailDrawer();

        Loaded += (_, _) =>
        {
            SyncFilterCombo();
            ApplyCurrentTheme();
            RebuildCardsGrid();
            RebuildDetailDrawer();
        };

        Closing += (_, e) =>
        {
            if (SettingsVm.CloseDashboardToTray && !App.CurrentApp.IsExiting)
            {
                e.Cancel = true;
                Hide();
            }
        };
    }

    public static void StyleComboBoxWithBlackText(ComboBox cb)
    {
        var blackBrush = new SolidColorBrush(Color.FromRgb(17, 24, 39));
        blackBrush.Freeze();
        cb.Foreground = blackBrush;
        cb.Background = Brushes.White;
        cb.BorderBrush = ThemePalette.BrushFromHex("#9CA3AF");
        System.Windows.Documents.TextElement.SetForeground(cb, blackBrush);

        var itemStyle = new Style(typeof(ComboBoxItem));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, blackBrush));
        itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.White));
        cb.ItemContainerStyle = itemStyle;
    }

    private static (Grid Host, TextBox Box, TextBlock Watermark) CreateWatermarkedTextBox(string placeholder, string tooltip)
    {
        var host = new Grid { Height = 34 };
        var box = new TextBox
        {
            Padding = new Thickness(10, 6, 10, 6),
            FontSize = 13,
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = tooltip
        };
        var watermark = new TextBlock
        {
            Text = placeholder,
            FontSize = 12.5,
            Margin = new Thickness(12, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        box.TextChanged += (_, _) =>
        {
            watermark.Visibility = string.IsNullOrEmpty(box.Text) ? Visibility.Visible : Visibility.Collapsed;
        };
        host.Children.Add(box);
        host.Children.Add(watermark);
        return (host, box, watermark);
    }

    private async Task ExecuteQuickAddCounterAsync()
    {
        ViewModel.NewCounterTitle = _newTitleBox.Text.Trim();
        ViewModel.NewCounterMemo = _newMemoBox.Text?.Trim() ?? string.Empty;

        await ViewModel.CreateCounterAsync();
        _newTitleBox.Text = string.Empty;
        _newMemoBox.Text = string.Empty;
        SyncFilterCombo();
        RebuildCardsGrid();
    }

    public void ToggleSidebar()
    {
        ViewModel.IsSidebarExpanded = !ViewModel.IsSidebarExpanded;
        if (ViewModel.IsSidebarExpanded)
        {
            _navColumn.Width = new GridLength(226);
            _navBorder.Padding = new Thickness(12, 14, 10, 14);
            _brandStack.Visibility = Visibility.Visible;
            _navButtonsStack.Visibility = Visibility.Visible;
            _sidebarToggleBtn.Content = "◀";
            _sidebarToggleBtn.ToolTip = T("Hide Left Sidebar");
            _sidebarToggleBtn.HorizontalAlignment = HorizontalAlignment.Right;
        }
        else
        {
            _navColumn.Width = new GridLength(42);
            _navBorder.Padding = new Thickness(5, 12, 5, 12);
            _brandStack.Visibility = Visibility.Collapsed;
            _navButtonsStack.Visibility = Visibility.Collapsed;
            _sidebarToggleBtn.Content = "☰";
            _sidebarToggleBtn.ToolTip = T("Show Left Sidebar");
            _sidebarToggleBtn.HorizontalAlignment = HorizontalAlignment.Center;
        }
    }

    private Button CreateNavButton(string label, string navFilter)
    {
        var btn = new Button
        {
            Content = T(label),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 2, 0, 2),
            FontSize = 13.5,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        content.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        border.AppendChild(content);
        btn.Template = new ControlTemplate(typeof(Button)) { VisualTree = border };

        btn.Click += (_, _) =>
        {
            if (string.Equals(navFilter, "Settings", StringComparison.OrdinalIgnoreCase))
            {
                ViewModel.NavigationFilter = "Settings";
                _cardsScrollViewer.Visibility = Visibility.Collapsed;
                _settingsScrollViewer.Content = BuildSettingsPanel();
                _settingsScrollViewer.Visibility = Visibility.Visible;
                _detailDrawerBorder.Visibility = Visibility.Collapsed;
            }
            else
            {
                _settingsScrollViewer.Visibility = Visibility.Collapsed;
                _cardsScrollViewer.Visibility = Visibility.Visible;
                string option = navFilter switch
                {
                    "All" => "All Counters",
                    "Pinned" => "Pinned Counters",
                    _ => navFilter
                };
                ViewModel.SelectedFilterOption = option;
                SyncFilterCombo();
                RebuildCardsGrid();
                RebuildDetailDrawer();
            }
        };
        return btn;
    }

    private void SyncFilterCombo()
    {
        _isUpdatingUi = true;
        var current = ViewModel.SelectedFilterOption;
        _singleFilterCombo.Items.Clear();
        foreach (var opt in ViewModel.FilterOptions.Take(MainViewModel.BuiltInFilters.Count))
        {
            _singleFilterCombo.Items.Add(new ComboOption(opt, T(opt)));
        }
        foreach (var category in ViewModel.FilterOptions.Skip(MainViewModel.BuiltInFilters.Count))
        {
            _singleFilterCombo.Items.Add(new ComboOption(category, category));
        }
        if (string.Equals(current, "Pinned", StringComparison.OrdinalIgnoreCase))
        {
            current = "Pinned Counters";
        }
        _singleFilterCombo.SelectedValue = ViewModel.FilterOptions.Contains(current) ? current : "All Counters";
        StyleComboBoxWithBlackText(_singleFilterCombo);
        _isUpdatingUi = false;
    }

    public void ApplyCurrentTheme()
    {
        bool isDark = ThemePalette.IsEffectiveDark(SettingsVm.AppTheme);
        Win11DwmHelper.ApplyWin11WindowStyle(this, useMica: false, isDark: isDark);

        Background = ThemePalette.BrushFromHex(isDark ? "#0F172A" : "#F3F4F6");

        _navBorder.Background = ThemePalette.BrushFromHex(isDark ? "#111827" : "#FFFFFF");
        _navBorder.BorderBrush = ThemePalette.BrushFromHex(isDark ? "#1F2937" : "#E5E7EB");
        _brandTitle.Foreground = ThemePalette.BrushFromHex(isDark ? "#F9FAFB" : "#111827");
        _brandSubtitle.Foreground = ThemePalette.BrushFromHex(isDark ? "#9CA3AF" : "#6B7280");

        _topCommandBorder.Background = ThemePalette.BrushFromHex(isDark ? "#111827" : "#FFFFFF");
        _topCommandBorder.BorderBrush = ThemePalette.BrushFromHex(isDark ? "#1F2937" : "#E5E7EB");

        var inputBg = ThemePalette.BrushFromHex(isDark ? "#1E293B" : "#FFFFFF");
        var inputFg = ThemePalette.BrushFromHex(isDark ? "#F9FAFB" : "#111827");
        var inputBorder = ThemePalette.BrushFromHex(isDark ? "#334155" : "#D1D5DB");
        var watermarkFg = ThemePalette.BrushFromHex(isDark ? "#64748B" : "#9CA3AF");

        _sidebarToggleBtn.Background = inputBg;
        _sidebarToggleBtn.Foreground = inputFg;
        _sidebarToggleBtn.BorderBrush = inputBorder;

        _newTitleBox.Background = inputBg;
        _newTitleBox.Foreground = inputFg;
        _newTitleBox.BorderBrush = inputBorder;
        _newTitleWatermark.Foreground = watermarkFg;

        _newMemoBox.Background = inputBg;
        _newMemoBox.Foreground = inputFg;
        _newMemoBox.BorderBrush = inputBorder;
        _newMemoWatermark.Foreground = watermarkFg;

        StyleComboBoxWithBlackText(_singleFilterCombo);

        _detailDrawerBorder.Background = ThemePalette.BrushFromHex(isDark ? "#111827" : "#FFFFFF");
        _detailDrawerBorder.BorderBrush = ThemePalette.BrushFromHex(isDark ? "#1F2937" : "#E5E7EB");

        var navStyle = new Style(typeof(Button));
        navStyle.Setters.Add(new Setter(Control.ForegroundProperty, ThemePalette.BrushFromHex(isDark ? "#E5E7EB" : "#1F2937")));
        navStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, ThemePalette.BrushFromHex(isDark ? "#23334B" : "#D4DEED")));
        navStyle.Triggers.Add(hover);
        foreach (var button in _navButtonsStack.Children.OfType<Button>())
        {
            button.Style = navStyle;
        }
        RebuildCardsGrid();
        RebuildDetailDrawer();
        if (_settingsScrollViewer.Visibility == Visibility.Visible)
        {
            _settingsScrollViewer.Content = BuildSettingsPanel();
        }
    }

    public void RebuildCardsGrid()
    {
        _cardsWrapPanel.Children.Clear();

        foreach (var cardVm in ViewModel.Counters)
        {
            _cardsWrapPanel.Children.Add(BuildCounterCardElement(cardVm));
        }
    }

    private UIElement BuildCounterCardElement(CounterCardViewModel c)
    {
        bool isAppDark = ThemePalette.IsEffectiveDark(SettingsVm.AppTheme);
        var (bg, header, fg, subtle, border, inputBg) = ThemePalette.GetStickerBrushes(c.ColorTheme, isAppDark);
        bool isSelected = ViewModel.SelectedCounter?.Id == c.Id;

        var cardBorder = new Border
        {
            Width = 435,
            Margin = new Thickness(0, 0, 14, 14),
            CornerRadius = new CornerRadius(10),
            Background = bg,
            BorderBrush = isSelected ? ThemePalette.BrushFromHex("#2563EB") : border,
            BorderThickness = new Thickness(isSelected ? 2.2 : 1.2)
        };

        var cardStack = new StackPanel();

        // ====================================================================
        // PART 1: TOP HEADER (Title + Color Dot, Pin 📌, Float ↗, Delete 🗑)
        // ====================================================================
        var hdrBorder = new Border
        {
            Background = header,
            CornerRadius = new CornerRadius(8, 8, 0, 0),
            Padding = new Thickness(12, 7, 8, 7)
        };
        var hdrGrid = new Grid();
        hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var titleBlock = new TextBlock
        {
            Text = c.Title,
            FontWeight = FontWeights.Bold,
            FontSize = 14.5,
            Foreground = fg,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 235,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleStack.Children.Add(titleBlock);

        if (c.HasCategoryTag)
        {
            var tagBadge = new Border
            {
                Background = border,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            tagBadge.Child = new TextBlock
            {
                Text = c.CategoryTag,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg
            };
            titleStack.Children.Add(tagBadge);
        }
        hdrGrid.Children.Add(titleStack);

        var actionBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        // Color selector cycle button
        var colorBtn = new Button
        {
            Content = "🎨",
            ToolTip = T("Change card color theme"),
            Width = 28,
            Height = 26,
            Background = Brushes.Transparent,
            Foreground = fg,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        colorBtn.Click += async (_, e) =>
        {
            e.Handled = true;
            await c.CycleColorThemeAsync();
            RebuildCardsGrid();
        };
        actionBtns.Children.Add(colorBtn);

        // Pin button
        var pinBtn = new Button
        {
            Content = c.IsPinnedToDashboard ? "📌" : "📍",
            ToolTip = T("Pin / Unpin counter"),
            Width = 28,
            Height = 26,
            Background = Brushes.Transparent,
            Foreground = fg,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        pinBtn.Click += async (_, e) =>
        {
            e.Handled = true;
            await c.TogglePinAsync();
            RebuildCardsGrid();
        };
        actionBtns.Children.Add(pinBtn);

        // Float sticker button
        var floatBtn = new Button
        {
            Content = "↗",
            ToolTip = T("Float as Always-on-Top Sticky Note Window"),
            Width = 28,
            Height = 26,
            FontWeight = FontWeights.Bold,
            Background = Brushes.Transparent,
            Foreground = fg,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        floatBtn.Click += (_, e) =>
        {
            e.Handled = true;
            c.OpenStickyNoteCommand.Execute(null);
        };
        actionBtns.Children.Add(floatBtn);

        // Delete button (Item #2: Visible Delete Counter button on every card)
        var deleteBtn = new Button
        {
            Content = "🗑",
            ToolTip = T("Delete counter"),
            Width = 28,
            Height = 26,
            Background = Brushes.Transparent,
            Foreground = ThemePalette.BrushFromHex(isAppDark ? "#F87171" : "#DC2626"),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        deleteBtn.Click += async (_, e) =>
        {
            e.Handled = true;
            await ViewModel.DeleteCounterAsync(c);
            SyncFilterCombo();
            RebuildCardsGrid();
            RebuildDetailDrawer();
        };
        actionBtns.Children.Add(deleteBtn);

        Grid.SetColumn(actionBtns, 1);
        hdrGrid.Children.Add(actionBtns);
        hdrBorder.Child = hdrGrid;
        cardStack.Children.Add(hdrBorder);

        // Urgent Reminder Banner if active
        if (c.IsUrgentBadgeActive)
        {
            var urgentBorder = new Border
            {
                Background = ThemePalette.BrushFromHex("#FEF2F2"),
                BorderBrush = ThemePalette.BrushFromHex("#F87171"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(10, 4, 10, 4)
            };
            var urgentDock = new DockPanel();
            var snoozeBtn = new Button { Content = T("Snooze 15m"), FontSize = 10.5, Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(4, 0, 0, 0) };
            snoozeBtn.Click += async (_, e) => { e.Handled = true; await c.SnoozeReminderAsync(); RebuildCardsGrid(); };
            var dismissBtn = new Button { Content = T("Dismiss"), FontSize = 10.5, Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(4, 0, 0, 0) };
            dismissBtn.Click += async (_, e) => { e.Handled = true; await c.DismissReminderAsync(); RebuildCardsGrid(); };
            DockPanel.SetDock(dismissBtn, Dock.Right);
            DockPanel.SetDock(snoozeBtn, Dock.Right);
            urgentDock.Children.Add(dismissBtn);
            urgentDock.Children.Add(snoozeBtn);
            urgentDock.Children.Add(new TextBlock
            {
                Text = T("🔔 Reminder Due!"),
                FontWeight = FontWeights.Bold,
                FontSize = 11.5,
                Foreground = ThemePalette.BrushFromHex("#B91C1C"),
                VerticalAlignment = VerticalAlignment.Center
            });
            urgentBorder.Child = urgentDock;
            cardStack.Children.Add(urgentBorder);
        }

        // ====================================================================
        // PART 2: MIDDLE SPLIT (Left Panel = Counter, Right Panel = Memo)
        // ====================================================================
        var middleGrid = new Grid { Margin = new Thickness(12, 10, 12, 10) };
        middleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(148) });
        middleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left Panel: Counter Value + (- / +) + (Undo / Reset)
        var leftCounterStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };

        var countText = new TextBlock
        {
            Text = c.CurrentValue.ToString(CultureInfo.InvariantCulture),
            FontSize = 38,
            FontWeight = FontWeights.Bold,
            Foreground = fg,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 6)
        };
        leftCounterStack.Children.Add(countText);

        var stepMemoBox = new TextBox
        {
            Padding = new Thickness(6, 3, 6, 3),
            FontSize = 11.5,
            Margin = new Thickness(0, 5, 0, 0),
            Background = inputBg,
            Foreground = fg,
            BorderBrush = border,
            Text = c.PendingStepMemo,
            Visibility = App.CurrentApp.Settings.StepMemoBehavior == StepMemoBehavior.NoStepMemoByDefault
                ? Visibility.Collapsed
                : Visibility.Visible,
            ToolTip = T("Optional 1-line step note for next +/- (or press Enter to save)")
        };

        var mainBtnsGrid = new Grid { Margin = new Thickness(0, 0, 0, 5) };
        mainBtnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        mainBtnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var decBtn = new Button
        {
            Content = $"−{Math.Abs(c.DefaultStep)}",
            FontWeight = FontWeights.Bold,
            FontSize = 16,
            Height = 36,
            Margin = new Thickness(0, 0, 3, 0),
            Cursor = Cursors.Hand,
            ToolTip = T("Decrement counter")
        };
        decBtn.Click += async (_, e) =>
        {
            e.Handled = true;
            c.PendingStepMemo = stepMemoBox.Text;
            await c.DecrementAsync();
            RebuildCardsGrid();
            RebuildDetailDrawer();
        };
        mainBtnsGrid.Children.Add(decBtn);

        var incBtn = new Button
        {
            Content = $"+{Math.Abs(c.DefaultStep)}",
            FontWeight = FontWeights.Bold,
            FontSize = 16,
            Height = 36,
            Margin = new Thickness(3, 0, 0, 0),
            Background = ThemePalette.BrushFromHex("#2563EB"),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = T("Increment counter")
        };
        incBtn.Click += async (_, e) =>
        {
            e.Handled = true;
            c.PendingStepMemo = stepMemoBox.Text;
            await c.IncrementAsync();
            RebuildCardsGrid();
            RebuildDetailDrawer();
        };
        Grid.SetColumn(incBtn, 1);
        mainBtnsGrid.Children.Add(incBtn);
        leftCounterStack.Children.Add(mainBtnsGrid);

        var utilBtnsGrid = new Grid();
        utilBtnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        utilBtnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var undoBtn = new Button
        {
            Content = T("↶ Undo"),
            ToolTip = T("Undo Last Step"),
            FontSize = 11,
            Height = 25,
            Margin = new Thickness(0, 0, 3, 0),
            Cursor = Cursors.Hand
        };
        undoBtn.Click += async (_, e) =>
        {
            e.Handled = true;
            await c.UndoLastStepAsync();
            RebuildCardsGrid();
            RebuildDetailDrawer();
        };
        utilBtnsGrid.Children.Add(undoBtn);

        var resetBtn = new Button
        {
            Content = T("↺ Reset"),
            ToolTip = T("Reset Counter to Initial Value"),
            FontSize = 11,
            Height = 25,
            Margin = new Thickness(3, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        resetBtn.Click += async (_, e) =>
        {
            e.Handled = true;
            c.PendingStepMemo = stepMemoBox.Text;
            await c.ResetCounterAsync();
            RebuildCardsGrid();
            RebuildDetailDrawer();
        };
        Grid.SetColumn(resetBtn, 1);
        utilBtnsGrid.Children.Add(resetBtn);
        leftCounterStack.Children.Add(utilBtnsGrid);

        middleGrid.Children.Add(leftCounterStack);

        // Right Panel: Directly Editable Multi-Line Memo TextBox + 1-Line Step Note Input
        var rightMemoGrid = new Grid();
        rightMemoGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        rightMemoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var memoHost = new Grid();
        var notepadBox = new TextBox
        {
            Text = c.NotepadContent,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Height = 84,
            Padding = new Thickness(7, 5, 7, 5),
            FontSize = 12,
            Background = inputBg,
            Foreground = fg,
            BorderBrush = border,
            ToolTip = T("Memo / Notepad (type directly here; saves automatically)")
        };
        var memoWatermark = new TextBlock
        {
            Text = T("Write memo / notes here..."),
            FontSize = 11.5,
            Foreground = subtle,
            Opacity = 0.7,
            Margin = new Thickness(9, 6, 6, 0),
            IsHitTestVisible = false,
            Visibility = string.IsNullOrEmpty(c.NotepadContent) ? Visibility.Visible : Visibility.Collapsed
        };
        notepadBox.TextChanged += (_, _) =>
        {
            c.NotepadContent = notepadBox.Text;
            memoWatermark.Visibility = string.IsNullOrEmpty(notepadBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        };
        notepadBox.LostFocus += async (_, _) =>
        {
            c.NotepadContent = notepadBox.Text;
            await App.CurrentApp.CounterService.UpdateNotepadAsync(c.Id, c.NotepadContent);
        };
        memoHost.Children.Add(notepadBox);
        memoHost.Children.Add(memoWatermark);
        rightMemoGrid.Children.Add(memoHost);

        // 1-line step memo input with watermark
        var stepMemoHost = new Grid();
        var stepWatermark = new TextBlock
        {
            Text = T("Step note (optional)..."),
            FontSize = 11,
            Foreground = subtle,
            Opacity = 0.7,
            Margin = new Thickness(8, 8, 6, 0),
            IsHitTestVisible = false,
            Visibility = string.IsNullOrEmpty(stepMemoBox.Text) ? Visibility.Visible : Visibility.Collapsed
        };
        stepMemoBox.TextChanged += (_, _) =>
        {
            stepWatermark.Visibility = string.IsNullOrEmpty(stepMemoBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        };
        stepMemoBox.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(stepMemoBox.Text))
            {
                c.PendingStepMemo = stepMemoBox.Text;
                await c.CommitInlineStepMemoAsync();
                RebuildCardsGrid();
                RebuildDetailDrawer();
            }
        };
        stepMemoHost.Children.Add(stepMemoBox);
        stepMemoHost.Children.Add(stepWatermark);
        Grid.SetRow(stepMemoHost, 1);
        rightMemoGrid.Children.Add(stepMemoHost);

        Grid.SetColumn(rightMemoGrid, 1);
        middleGrid.Children.Add(rightMemoGrid);
        cardStack.Children.Add(middleGrid);

        // ====================================================================
        // PART 3: BOTTOM BAR (Goal / Target Input & Latest Log Status)
        // ====================================================================
        var footerBorder = new Border
        {
            Background = header,
            BorderBrush = border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(0, 0, 8, 8),
            Padding = new Thickness(12, 6, 10, 6)
        };

        var footerStack = new StackPanel();
        var footerRow = new Grid();
        footerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var goalLabel = new TextBlock
        {
            Text = $"🎯 {c.TargetSummaryText}",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = fg,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };
        footerRow.Children.Add(goalLabel);

        // Inline target goal edit box
        var goalBox = new TextBox
        {
            Text = c.TargetValue?.ToString(CultureInfo.InvariantCulture) ?? "",
            Width = 42,
            Height = 22,
            FontSize = 11,
            Padding = new Thickness(4, 1, 4, 1),
            Background = inputBg,
            Foreground = fg,
            BorderBrush = border,
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = T("Set Target Goal (enter number and press Enter)")
        };
        async Task CommitGoalAsync()
        {
            int? newGoal = int.TryParse(goalBox.Text.Trim(), out int gv) && gv > 0 ? gv : null;
            if (c.TargetValue != newGoal)
            {
                c.Item.TargetValue = newGoal;
                c.Item.TargetBehavior = newGoal.HasValue ? TargetBehavior.GoalCelebrate : TargetBehavior.None;
                c.SyncFromModel(c.Item);
                await c.SaveMetadataAsync();
                RebuildCardsGrid();
            }
        }
        goalBox.LostFocus += async (_, _) => await CommitGoalAsync();
        goalBox.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter) await CommitGoalAsync();
        };
        Grid.SetColumn(goalBox, 1);
        footerRow.Children.Add(goalBox);

        var latestLogBlock = new TextBlock
        {
            Text = c.LatestLogSummaryText,
            FontSize = 11,
            Foreground = subtle,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(8, 0, 6, 0),
            ToolTip = c.LatestLogSummaryText
        };
        Grid.SetColumn(latestLogBlock, 2);
        footerRow.Children.Add(latestLogBlock);

        var moreBtn = new Button
        {
            Content = "⚙",
            ToolTip = T("Open Counter Settings & Step History"),
            Width = 24,
            Height = 22,
            FontSize = 11.5,
            Background = Brushes.Transparent,
            Foreground = fg,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        moreBtn.Click += (_, e) =>
        {
            e.Handled = true;
            ViewModel.SelectedCounter = (ViewModel.SelectedCounter?.Id == c.Id) ? null : c;
            RebuildCardsGrid();
            RebuildDetailDrawer();
        };
        Grid.SetColumn(moreBtn, 3);
        footerRow.Children.Add(moreBtn);

        footerStack.Children.Add(footerRow);

        if (c.HasTarget)
        {
            footerStack.Children.Add(new ProgressBar
            {
                Height = 4,
                Minimum = 0,
                Maximum = 100,
                Value = c.ProgressPercentage,
                Margin = new Thickness(0, 4, 0, 0)
            });
        }

        footerBorder.Child = footerStack;
        cardStack.Children.Add(footerBorder);

        cardBorder.Child = cardStack;
        return cardBorder;
    }

    public void RebuildDetailDrawer()
    {
        var c = ViewModel.SelectedCounter;
        if (c == null || ViewModel.IsSettingsSelected)
        {
            _detailDrawerBorder.Visibility = Visibility.Collapsed;
            return;
        }

        bool isDark = ThemePalette.IsEffectiveDark(SettingsVm.AppTheme);
        var fg = ThemePalette.BrushFromHex(isDark ? "#F9FAFB" : "#111827");
        var subtle = ThemePalette.BrushFromHex(isDark ? "#9CA3AF" : "#4B5563");

        _detailDrawerBorder.Visibility = Visibility.Visible;
        _detailContentStack.Children.Clear();

        var hdrDock = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var closeBtn = new Button { Content = "✕", Width = 28, Height = 26 };
        closeBtn.Click += (_, _) =>
        {
            ViewModel.SelectedCounter = null;
            RebuildCardsGrid();
            RebuildDetailDrawer();
        };
        DockPanel.SetDock(closeBtn, Dock.Right);
        hdrDock.Children.Add(closeBtn);
        hdrDock.Children.Add(new TextBlock
        {
            Text = T("Counter Settings & History"),
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = fg,
            VerticalAlignment = VerticalAlignment.Center
        });
        _detailContentStack.Children.Add(hdrDock);

        var titleBox = AddLabeledTextBox(_detailContentStack, "Title:", c.Title, isDark);
        var tagBox = AddLabeledTextBox(_detailContentStack, "Category Tag:", c.CategoryTag, isDark);
        var stepBox = AddLabeledTextBox(_detailContentStack, "Default Step:", c.DefaultStep.ToString(CultureInfo.InvariantCulture), isDark);
        var targetBox = AddLabeledTextBox(_detailContentStack, "Target Value (optional):", c.TargetValue?.ToString(CultureInfo.InvariantCulture) ?? "", isDark);
        var hotkeyBox = AddLabeledTextBox(_detailContentStack, "Global Hotkey (e.g. Ctrl+Alt+Up):", c.QuickIncrementHotkey ?? "", isDark);
        var reminderAtBox = AddLabeledTextBox(
            _detailContentStack,
            "Next Reminder (local yyyy-MM-dd HH:mm):",
            c.NextReminderAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "",
            isDark);
        var recurringMinutesBox = AddLabeledTextBox(
            _detailContentStack,
            "Repeat Every Minutes (optional):",
            c.RecurringReminderInterval.HasValue
                ? c.RecurringReminderInterval.Value.TotalMinutes.ToString("0.##", CultureInfo.InvariantCulture)
                : "",
            isDark);

        var colorCombo = AddLabeledCombo(_detailContentStack, "Sticker Color Theme:", Enum.GetValues<StickerColorTheme>(), c.ColorTheme, isDark);
        var targetBehaviorCombo = AddLabeledCombo(_detailContentStack, "Target Behavior:", Enum.GetValues<TargetBehavior>(), c.TargetBehavior, isDark);
        var resetCombo = AddLabeledCombo(_detailContentStack, "Auto-Reset Period:", Enum.GetValues<ResetPeriod>(), c.AutoResetPeriod, isDark);
        var reminderCombo = AddLabeledCombo(_detailContentStack, "Reminder Mode:", Enum.GetValues<ReminderMode>(), c.ReminderMode, isDark);

        var savePropsBtn = new Button
        {
            Content = T("💾 Save Counter Settings"),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 6, 0, 10),
            FontWeight = FontWeights.SemiBold,
            Background = ThemePalette.BrushFromHex("#2563EB"),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        savePropsBtn.Click += async (_, _) =>
        {
            c.Item.Title = string.IsNullOrWhiteSpace(titleBox.Text) ? T("Counter") : titleBox.Text.Trim();
            c.Item.CategoryTag = tagBox.Text?.Trim() ?? string.Empty;
            c.Item.DefaultStep = int.TryParse(stepBox.Text, out int st) && st != 0 ? st : 1;
            c.Item.TargetValue = int.TryParse(targetBox.Text, out int tv) && tv > 0 ? tv : null;
            c.Item.QuickIncrementHotkey = string.IsNullOrWhiteSpace(hotkeyBox.Text) ? null : hotkeyBox.Text.Trim();
            if (colorCombo.SelectedValue is StickerColorTheme th) c.Item.ColorTheme = th;
            if (targetBehaviorCombo.SelectedValue is TargetBehavior tb) c.Item.TargetBehavior = tb;
            if (resetCombo.SelectedValue is ResetPeriod rp) c.Item.AutoResetPeriod = rp;
            if (reminderCombo.SelectedValue is ReminderMode rm) c.Item.ReminderMode = rm;

            if (string.IsNullOrWhiteSpace(reminderAtBox.Text))
            {
                c.Item.NextReminderAt = null;
            }
            else if (DateTime.TryParseExact(
                reminderAtBox.Text.Trim(),
                "yyyy-MM-dd HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out var reminderLocalTime))
            {
                c.Item.NextReminderAt = new DateTimeOffset(reminderLocalTime);
            }
            else
            {
                MessageBox.Show(this, T("Enter the reminder as yyyy-MM-dd HH:mm."), T("Invalid reminder"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(recurringMinutesBox.Text))
            {
                c.Item.RecurringReminderInterval = null;
            }
            else if (double.TryParse(recurringMinutesBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var minutes) && minutes > 0)
            {
                c.Item.RecurringReminderInterval = TimeSpan.FromMinutes(minutes);
            }
            else
            {
                MessageBox.Show(this, T("Repeat minutes must be a positive number."), T("Invalid reminder"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            c.SyncFromModel(c.Item);
            await c.SaveMetadataAsync();
            SyncFilterCombo();
            RebuildCardsGrid();
        };
        _detailContentStack.Children.Add(savePropsBtn);

        // Archive & Delete Row
        var dangerRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        var archiveBtn = new Button
        {
            Content = T(c.IsArchived ? "Unarchive Counter" : "Archive Counter"),
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(0, 0, 8, 0)
        };
        archiveBtn.Click += async (_, _) =>
        {
            await c.ToggleArchiveAsync();
            ViewModel.ApplyFilterInMemory();
            RebuildCardsGrid();
            RebuildDetailDrawer();
        };
        var deleteBtn = new Button
        {
            Content = T("🗑️ Delete Counter"),
            Padding = new Thickness(8, 4, 8, 4),
            Background = ThemePalette.BrushFromHex("#FEE2E2"),
            Foreground = ThemePalette.BrushFromHex("#991B1B")
        };
        deleteBtn.Click += async (_, _) =>
        {
            await ViewModel.DeleteCounterAsync(c);
            SyncFilterCombo();
            RebuildCardsGrid();
            RebuildDetailDrawer();
        };
        dangerRow.Children.Add(archiveBtn);
        dangerRow.Children.Add(deleteBtn);
        _detailContentStack.Children.Add(dangerRow);

        // Step-Memo History Timeline
        _detailContentStack.Children.Add(new Separator { Margin = new Thickness(0, 4, 0, 10) });
        _detailContentStack.Children.Add(new TextBlock
        {
            Text = T("📜 Step-Memo History ({0} entries)", c.RecentLogs.Count),
            FontWeight = FontWeights.SemiBold,
            Foreground = fg,
            Margin = new Thickness(0, 0, 0, 8)
        });

        foreach (var log in c.RecentLogs)
        {
            var logBorder = new Border
            {
                Background = ThemePalette.BrushFromHex(isDark ? "#1E293B" : "#F9FAFB"),
                BorderBrush = ThemePalette.BrushFromHex(isDark ? "#334155" : "#E5E7EB"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 6)
            };
            var logStack = new StackPanel();
            var sign = log.Delta >= 0 ? $"+{log.Delta}" : log.Delta.ToString(CultureInfo.InvariantCulture);
            var periodInfo = string.IsNullOrWhiteSpace(log.PeriodLabel) ? "" : $" [{log.PeriodLabel}]";
            logStack.Children.Add(new TextBlock
            {
                Text = $"{log.Timestamp.ToLocalTime():yyyy-MM-dd HH:mm:ss}  •  {sign} ({log.PreviousValue} → {log.NewValue})  •  {T(log.ChangeType.ToString())}{periodInfo}",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = subtle
            });

            var logMemoBox = new TextBox
            {
                Text = log.StepMemo,
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 0),
                Padding = new Thickness(4, 2, 4, 2),
                Background = ThemePalette.BrushFromHex(isDark ? "#0F172A" : "#FFFFFF"),
                Foreground = fg,
                ToolTip = T("Edit step memo (saves automatically on focus loss)")
            };
            var capturedLogId = log.Id;
            logMemoBox.LostFocus += async (_, _) =>
            {
                log.StepMemo = logMemoBox.Text;
                await App.CurrentApp.CounterService.UpdateLatestStepMemoAsync(capturedLogId, logMemoBox.Text);
                RebuildCardsGrid();
            };
            logStack.Children.Add(logMemoBox);
            logBorder.Child = logStack;
            _detailContentStack.Children.Add(logBorder);
        }
    }

    private static TextBox AddLabeledTextBox(StackPanel parent, string label, string initialValue, bool isDark)
    {
        parent.Children.Add(new TextBlock
        {
            Text = T(label),
            FontSize = 11.5,
            Foreground = ThemePalette.BrushFromHex(isDark ? "#D1D5DB" : "#4B5563"),
            Margin = new Thickness(0, 3, 0, 2)
        });
        var tb = new TextBox
        {
            Text = initialValue,
            Padding = new Thickness(6, 4, 6, 4),
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 4),
            Background = ThemePalette.BrushFromHex(isDark ? "#1E293B" : "#FFFFFF"),
            Foreground = ThemePalette.BrushFromHex(isDark ? "#F9FAFB" : "#111827"),
            BorderBrush = ThemePalette.BrushFromHex(isDark ? "#334155" : "#D1D5DB")
        };
        parent.Children.Add(tb);
        return tb;
    }

    private sealed record ComboOption(object Value, string Label);

    private static ComboBox AddLabeledCombo<TValue>(StackPanel parent, string label, IEnumerable<TValue> items, TValue selected, bool isDark, Func<TValue, string>? display = null)
        where TValue : notnull
    {
        var heading = new TextBlock
        {
            Text = T(label),
            FontSize = 11.5,
            Foreground = ThemePalette.BrushFromHex(isDark ? "#D1D5DB" : "#4B5563"),
            Margin = new Thickness(0, 3, 0, 2)
        };
        parent.Children.Add(heading);
        var cb = new ComboBox
        {
            ItemsSource = items.Select(value => new ComboOption(value, display?.Invoke(value) ?? T(value.ToString()!))).ToArray(),
            DisplayMemberPath = nameof(ComboOption.Label),
            SelectedValuePath = nameof(ComboOption.Value),
            SelectedValue = selected,
            FontSize = 12,
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(0, 0, 0, 4)
        };
        System.Windows.Automation.AutomationProperties.SetLabeledBy(cb, heading);
        StyleComboBoxWithBlackText(cb);
        parent.Children.Add(cb);
        return cb;
    }

    private UIElement BuildSettingsPanel()
    {
        bool isDark = ThemePalette.IsEffectiveDark(SettingsVm.AppTheme);
        var fg = ThemePalette.BrushFromHex(isDark ? "#F9FAFB" : "#111827");
        var subtle = ThemePalette.BrushFromHex(isDark ? "#9CA3AF" : "#4B5563");
        var cardBg = ThemePalette.BrushFromHex(isDark ? "#111827" : "#FFFFFF");
        var cardBorder = ThemePalette.BrushFromHex(isDark ? "#1F2937" : "#E5E7EB");

        var stack = new StackPanel { MaxWidth = 680, HorizontalAlignment = HorizontalAlignment.Left };

        stack.Children.Add(new TextBlock
        {
            Text = T("⚙️ Application Settings & Local Data Export"),
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            Foreground = fg,
            Margin = new Thickness(0, 0, 0, 6)
        });
        stack.Children.Add(new TextBlock
        {
            Text = T("Configure theme (Follow System, Light, Dark), startup mode, and export/backup your local SQLite data."),
            FontSize = 12.5,
            Foreground = subtle,
            Margin = new Thickness(0, 0, 0, 16)
        });

        var card = new Border
        {
            Background = cardBg,
            BorderBrush = cardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 18)
        };
        var form = new StackPanel();

        var languages = new[] { AppLanguage.FollowSystem, AppLanguage.English, AppLanguage.SimplifiedChinese, AppLanguage.Japanese };
        var languageCombo = AddLabeledCombo(form, "Language", languages, SettingsVm.Settings.Language, isDark, language => language switch
        {
            AppLanguage.FollowSystem => T("Follow System"),
            AppLanguage.SimplifiedChinese => "简体中文",
            AppLanguage.Japanese => "日本語",
            _ => "English"
        });
        form.Children.Add(new TextBlock
        {
            Text = T("Restart MemoCounter to apply the language change."),
            Foreground = subtle,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        });
        var launchCombo = AddLabeledCombo(form, "Startup Launch Mode:", SettingsVm.AvailableLaunchModes, SettingsVm.LaunchMode, isDark);
        var memoBehaviorCombo = AddLabeledCombo(form, "Step-Memo Behavior:", SettingsVm.AvailableStepMemoBehaviors, SettingsVm.StepMemoBehavior, isDark);
        var themeCombo = AddLabeledCombo(form, "Application Theme (Follow System / Light / Dark):", SettingsVm.AvailableAppThemes, SettingsVm.AppTheme, isDark);
        var opacityBox = AddLabeledTextBox(form, "Sticky Note Opacity (0.40 - 1.00):", SettingsVm.StickyNoteOpacity.ToString("0.00", CultureInfo.InvariantCulture), isDark);
        var dataDirBox = AddLabeledTextBox(form, "Local Data Directory Path:", SettingsVm.DataDirectoryPath, isDark);

        var trayCheck = new CheckBox { Content = T("Enable System Tray Icon"), Foreground = fg, IsChecked = SettingsVm.EnableSystemTrayIcon, Margin = new Thickness(0, 6, 0, 4) };
        var closeTrayCheck = new CheckBox { Content = T("Minimize Dashboard to System Tray on Close"), Foreground = fg, IsChecked = SettingsVm.CloseDashboardToTray, Margin = new Thickness(0, 4, 0, 4) };
        var hotkeyCheck = new CheckBox { Content = T("Enable Global Increment Hotkeys"), Foreground = fg, IsChecked = SettingsVm.EnableGlobalHotkeys, Margin = new Thickness(0, 4, 0, 12) };
        form.Children.Add(trayCheck);
        form.Children.Add(closeTrayCheck);
        form.Children.Add(hotkeyCheck);

        var statusText = new TextBlock
        {
            Text = SettingsVm.StatusMessage,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemePalette.BrushFromHex(isDark ? "#60A5FA" : "#1D4ED8"),
            Margin = new Thickness(0, 8, 0, 8),
            TextWrapping = TextWrapping.Wrap
        };

        // Live theme change when selecting in Settings dropdown as well
        themeCombo.SelectionChanged += async (_, _) =>
        {
            if (themeCombo.SelectedValue is string newTheme && !string.Equals(SettingsVm.AppTheme, newTheme, StringComparison.OrdinalIgnoreCase))
            {
                SettingsVm.AppTheme = newTheme;
                await SettingsVm.SaveSettingsAsync();
                ApplyCurrentTheme();
            }
        };

        var saveBtn = new Button
        {
            Content = T("Save Settings"),
            Padding = new Thickness(14, 7, 14, 7),
            FontWeight = FontWeights.SemiBold,
            Background = ThemePalette.BrushFromHex("#2563EB"),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = Cursors.Hand
        };
        saveBtn.Click += async (_, _) =>
        {
            if (languageCombo.SelectedValue is AppLanguage language) SettingsVm.Settings.Language = language;
            if (launchCombo.SelectedValue is AppLaunchMode lm) SettingsVm.LaunchMode = lm;
            if (memoBehaviorCombo.SelectedValue is StepMemoBehavior sb) SettingsVm.StepMemoBehavior = sb;
            if (themeCombo.SelectedValue is string th) SettingsVm.AppTheme = th;
            if (double.TryParse(opacityBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double op))
                SettingsVm.StickyNoteOpacity = op;
            SettingsVm.DataDirectoryPath = string.IsNullOrWhiteSpace(dataDirBox.Text) ? "./data" : dataDirBox.Text.Trim();
            SettingsVm.EnableSystemTrayIcon = trayCheck.IsChecked == true;
            SettingsVm.CloseDashboardToTray = closeTrayCheck.IsChecked == true;
            SettingsVm.EnableGlobalHotkeys = hotkeyCheck.IsChecked == true;

            await SettingsVm.SaveSettingsAsync();
        };
        form.Children.Add(saveBtn);
        card.Child = form;
        stack.Children.Add(card);

        // Export & Backup Card
        var exportCard = new Border
        {
            Background = cardBg,
            BorderBrush = cardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18)
        };
        var expStack = new StackPanel();
        expStack.Children.Add(new TextBlock
        {
            Text = T("📦 One-Click Export & SQLite Database Backup"),
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = fg,
            Margin = new Thickness(0, 0, 0, 10)
        });

        var btnWrap = new WrapPanel();

        var jsonBtn = new Button { Content = T("📄 Export JSON"), Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 10, 8), Cursor = Cursors.Hand };
        jsonBtn.Click += async (_, _) => { await SettingsVm.ExportJsonAsync(); statusText.Text = SettingsVm.StatusMessage; };

        var csvBtn = new Button { Content = T("📊 Export CSV Logs"), Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 10, 8), Cursor = Cursors.Hand };
        csvBtn.Click += async (_, _) => { await SettingsVm.ExportCsvAsync(); statusText.Text = SettingsVm.StatusMessage; };

        var mdBtn = new Button { Content = T("📝 Export Markdown Notes"), Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 10, 8), Cursor = Cursors.Hand };
        mdBtn.Click += async (_, _) => { await SettingsVm.ExportMarkdownAsync(); statusText.Text = SettingsVm.StatusMessage; };

        var backupBtn = new Button { Content = T("🗄️ Backup SQLite Database"), Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 10, 8), Cursor = Cursors.Hand };
        backupBtn.Click += async (_, _) => { await SettingsVm.CreateBackupAsync(); statusText.Text = SettingsVm.StatusMessage; };

        btnWrap.Children.Add(jsonBtn);
        btnWrap.Children.Add(csvBtn);
        btnWrap.Children.Add(mdBtn);
        btnWrap.Children.Add(backupBtn);

        expStack.Children.Add(btnWrap);
        expStack.Children.Add(statusText);
        exportCard.Child = expStack;
        stack.Children.Add(exportCard);

        return stack;
    }

    public void Receive(CounterUpdatedMessage message)
    {
        Dispatcher.Invoke(() =>
        {
            RebuildCardsGrid();
            if (ViewModel.SelectedCounter?.Id == message.Value.Id)
            {
                RebuildDetailDrawer();
            }
        });
    }

    public void Receive(CounterDeletedMessage message)
    {
        Dispatcher.Invoke(() =>
        {
            SyncFilterCombo();
            RebuildCardsGrid();
            RebuildDetailDrawer();
        });
    }

    public void Receive(AppSettingsChangedMessage message)
    {
        Dispatcher.Invoke(() =>
        {
            ApplyCurrentTheme();
            RebuildCardsGrid();
        });
    }
}

public partial class App : Application
{
    private CancellationTokenSource? _timerCts;
    private MainDashboardWindow? _mainWindow;
    public bool IsExiting { get; private set; }

    public static App CurrentApp { get; private set; } = null!;
    internal AppLanguage DisplayLanguage { get; private set; } = AppLanguage.English;

    internal static string T(string english) =>
        UiText.Translate(CurrentApp?.DisplayLanguage ?? AppLanguage.English, english);

    internal static string T(string english, params object[] args) => string.Format(T(english), args);

    public string ProjectRootPath { get; }
    public string DataDirectoryPath { get; }
    public string DatabaseFilePath { get; }
    public string SettingsFilePath { get; }

    public MemoCounterDb Db { get; }
    public CounterService CounterService { get; }
    public ReminderAndResetEngine ReminderEngine { get; }
    public ExportAndBackupService ExportService { get; }

    public AppSettings Settings { get; private set; }
    public MainViewModel MainViewModel { get; }
    public SettingsViewModel SettingsViewModel { get; private set; }
    public DesktopWindowManager WindowManager { get; }
    public DesktopTrayAndHotkeyService TrayService { get; }

    public App()
    {
        CurrentApp = this;

        ProjectRootPath = ResolveProjectRoot();
        AppIconProvider.EnsureIconFilesExist(ProjectRootPath);

        DataDirectoryPath = Path.Combine(ProjectRootPath, "data");
        Directory.CreateDirectory(DataDirectoryPath);

        DatabaseFilePath = Path.Combine(DataDirectoryPath, "memocounter.db");
        SettingsFilePath = Path.Combine(DataDirectoryPath, "settings.json");

        Db = new MemoCounterDb(DatabaseFilePath);
        CounterService = new CounterService(Db);
        ReminderEngine = new ReminderAndResetEngine(CounterService);
        ExportService = new ExportAndBackupService(Db);

        Settings = new AppSettings { DataDirectoryPath = "./data", AppTheme = "Follow System" };
        WindowManager = new DesktopWindowManager(CounterService, Settings);
        TrayService = new DesktopTrayAndHotkeyService(CounterService, WindowManager, Settings);

        MainViewModel = new MainViewModel(CounterService, ReminderEngine);
        SettingsViewModel = new SettingsViewModel(Settings, ExportService, SettingsFilePath, DatabaseFilePath);

        ReminderEngine.ReminderTriggered += (_, item) =>
        {
            if (item.ReminderMode is ReminderMode.WindowsToast or ReminderMode.Both)
            {
                TrayService.ShowBalloonNotification(T("Reminder: {0}", item.Title), T("Current count: {0}", item.CurrentValue));
            }
            WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(item));
        };

        ReminderEngine.AutoResetCompleted += (_, result) =>
        {
            TrayService.ShowBalloonNotification(
                T("Auto-Reset: {0}", result.Counter.Title),
                T("Previous count: {0} · Current count: {1}", result.LogEntry.PreviousValue, result.Counter.CurrentValue));
            WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(result.Counter, result));
        };
    }

    private static string ResolveProjectRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MemoCounter.sln")))
            {
                return directory.FullName;
            }
        }
        return AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private bool _dataInitialized;

    public async Task InitializeDataAndStarterCountersAsync()
    {
        if (_dataInitialized) return;
        await Db.InitializeAsync().ConfigureAwait(false);

        if (File.Exists(SettingsFilePath))
        {
            var loaded = await ExportService.LoadSettingsAsync(SettingsFilePath).ConfigureAwait(false);
            loaded.DataDirectoryPath = "./data";
            if (string.Equals(loaded.AppTheme, "System", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(loaded.AppTheme))
            {
                loaded.AppTheme = "Follow System";
            }
            if (!Enum.IsDefined(loaded.Language))
            {
                loaded.Language = AppLanguage.FollowSystem;
            }
            Settings = loaded;
        }
        else
        {
            Settings.DataDirectoryPath = "./data";
            Settings.AppTheme = "Follow System";
            await ExportService.SaveSettingsAsync(Settings, SettingsFilePath).ConfigureAwait(false);
        }

        DisplayLanguage = UiText.ResolveLanguage(Settings.Language, CultureInfo.CurrentUICulture);
        WeakReferenceMessenger.Default.Send(new AppSettingsChangedMessage(Settings));
        SettingsViewModel = new SettingsViewModel(Settings, ExportService, SettingsFilePath, DatabaseFilePath);

        var existing = await CounterService.GetCountersAsync(includeArchived: true).ConfigureAwait(false);
        if (existing.Count == 0)
        {
            var water = await CounterService.CreateCounterAsync(new CounterItem
            {
                Title = "Daily Water Glasses",
                CategoryTag = "Health",
                CurrentValue = 3,
                DefaultStep = 1,
                InitialValue = 0,
                TargetValue = 8,
                TargetBehavior = TargetBehavior.GoalCelebrate,
                ColorTheme = StickerColorTheme.Mint,
                AutoResetPeriod = ResetPeriod.Daily,
                IsPinnedToDashboard = true,
                NotepadContent = "# Hydration Tracker\n- [x] Morning glass\n- [ ] Afternoon refill\n- Target: 8 glasses (2L) per day"
            }).ConfigureAwait(false);
            await CounterService.ApplyStepAsync(water.Id, 1, "Post-workout glass of water").ConfigureAwait(false);

            var pomodoro = await CounterService.CreateCounterAsync(new CounterItem
            {
                Title = "Focus Pomodoro Sessions",
                CategoryTag = "Productivity",
                CurrentValue = 2,
                DefaultStep = 1,
                InitialValue = 0,
                TargetValue = 6,
                TargetBehavior = TargetBehavior.GoalCelebrate,
                ColorTheme = StickerColorTheme.Yellow,
                AutoResetPeriod = ResetPeriod.Daily,
                IsPinnedToDashboard = true,
                QuickIncrementHotkey = "Ctrl+Alt+Up",
                NotepadContent = "# Deep Work Notes\n- Session 1: Core SQLite repository\n- Session 2: Windows 11 Sticky UI"
            }).ConfigureAwait(false);
            await CounterService.ApplyStepAsync(pomodoro.Id, 1, "Completed Windows 11 desktop build").ConfigureAwait(false);

            await CounterService.CreateCounterAsync(new CounterItem
            {
                Title = "Sprint PRs & Bug Fixes",
                CategoryTag = "Engineering",
                CurrentValue = 5,
                DefaultStep = 1,
                InitialValue = 0,
                ColorTheme = StickerColorTheme.Sky,
                AutoResetPeriod = ResetPeriod.Weekly,
                IsPinnedToDashboard = true,
                NotepadContent = "Track pull requests reviewed and bugs resolved this week."
            }).ConfigureAwait(false);
        }

        await MainViewModel.RefreshAsync().ConfigureAwait(false);
        await ReminderEngine.EvaluateTickAsync(DateTimeOffset.Now).ConfigureAwait(false);
        _dataInitialized = true;
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        InitializeDataAndStarterCountersAsync().GetAwaiter().GetResult();

        _mainWindow = new MainDashboardWindow(MainViewModel, SettingsViewModel);
        MainWindow = _mainWindow;

        switch (Settings.LaunchMode)
        {
            case AppLaunchMode.DashboardAndStickies:
                _mainWindow.Show();
                WindowManager.RestoreOpenStickyNotes(MainViewModel.Counters);
                break;
            case AppLaunchMode.StickiesOnly:
                WindowManager.RestoreOpenStickyNotes(MainViewModel.Counters);
                if (WindowManager.OpenWindows.Count == 0 && MainViewModel.Counters.Count > 0)
                {
                    WindowManager.OpenOrFocusStickyNote(MainViewModel.Counters[0]);
                }
                break;
            case AppLaunchMode.SystemTrayMinimized:
                WindowManager.RestoreOpenStickyNotes(MainViewModel.Counters);
                break;
            default:
                _mainWindow.Show();
                break;
        }

        await TrayService.InitializeAsync(_mainWindow);
        StartBackgroundTimer();
    }

    public void ShowMainWindow()
    {
        if (_mainWindow == null)
        {
            _mainWindow = new MainDashboardWindow(MainViewModel, SettingsViewModel);
        }
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }
        _mainWindow.Activate();
    }

    public void ExitApplication()
    {
        IsExiting = true;
        _timerCts?.Cancel();
        TrayService.Dispose();
        WindowManager.CloseAllStickyNotes();
        Shutdown();
    }

    private void StartBackgroundTimer()
    {
        _timerCts?.Cancel();
        _timerCts = new CancellationTokenSource();
        _ = RunBackgroundTimerAsync(_timerCts.Token);
    }

    private async Task RunBackgroundTimerAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        try
        {
            while (!token.IsCancellationRequested && await timer.WaitForNextTickAsync(token))
            {
                try
                {
                    await ReminderEngine.EvaluateTickAsync(DateTimeOffset.Now);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"MemoCounter scheduled evaluation failed: {ex}");
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Any(a => string.Equals(a, "--generate-icons", StringComparison.OrdinalIgnoreCase)))
        {
            string root = ResolveProjectRoot();
            AppIconProvider.EnsureIconFilesExist(root);
            Console.WriteLine($"[OK] Generated MemoCounter.ico in {root}\\app and {root}\\src\\MemoCounter.App\\Assets");
            return 0;
        }

        if (args.Any(a => string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(a, "--verify", StringComparison.OrdinalIgnoreCase)))
        {
            var app = new App();
            app.InitializeDataAndStarterCountersAsync().GetAwaiter().GetResult();
            app.SettingsViewModel.ExportJsonAsync().GetAwaiter().GetResult();
            app.SettingsViewModel.ExportCsvAsync().GetAwaiter().GetResult();
            app.SettingsViewModel.ExportMarkdownAsync().GetAwaiter().GetResult();
            app.SettingsViewModel.CreateBackupAsync().GetAwaiter().GetResult();
            Console.WriteLine("====================================================");
            Console.WriteLine(" MemoCounter Desktop App - Smoke Verification PASS");
            Console.WriteLine("====================================================");
            Console.WriteLine($"  Database : {app.DatabaseFilePath} (Exists={File.Exists(app.DatabaseFilePath)})");
            Console.WriteLine($"  Settings : {app.SettingsFilePath} (Exists={File.Exists(app.SettingsFilePath)})");
            Console.WriteLine($"  Theme    : {app.Settings.AppTheme} (EffectiveDark={ThemePalette.IsEffectiveDark(app.Settings.AppTheme)})");
            Console.WriteLine($"  Counters : {app.MainViewModel.Counters.Count} loaded in MainViewModel");
            Console.WriteLine($"  Status   : {app.SettingsViewModel.StatusMessage}");
            Console.WriteLine("====================================================");
            return 0;
        }

        using var guiMutex = new Mutex(true, @"Local\MemoCounterAppMutex", out var createdNew);
        if (!createdNew)
        {
            return 0;
        }

        var wpfApp = new App();
        wpfApp.InitializeDataAndStarterCountersAsync().GetAwaiter().GetResult();
        return wpfApp.Run();
    }
}
