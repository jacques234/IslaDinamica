using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using Windows.Storage.Streams;

namespace IslaDinamica.Services;

internal static class AppIconLoader
{
    public static async Task<byte[]?> LoadAsync(string? appUserModelId, AppInfo? appInfo)
    {
        var fromShell = TryLoadFromShell(appUserModelId);
        if (fromShell is { Length: > 0 })
        {
            return fromShell;
        }

        return await TryLoadFromWinRtAsync(appInfo).ConfigureAwait(false);
    }

    private static async Task<byte[]?> TryLoadFromWinRtAsync(AppInfo? appInfo)
    {
        if (appInfo?.DisplayInfo is null)
        {
            return null;
        }

        try
        {
            var logo = appInfo.DisplayInfo.GetLogo(new Windows.Foundation.Size(96, 96));
            using var stream = await logo.OpenReadAsync();
            if (stream.Size == 0 || stream.Size > 2_000_000)
            {
                return null;
            }

            var reader = new DataReader(stream.GetInputStreamAt(0));
            await reader.LoadAsync((uint)stream.Size);
            var buffer = new byte[stream.Size];
            reader.ReadBytes(buffer);
            reader.Dispose();

            return LooksLikeRasterImage(buffer) ? buffer : null;
        }
        catch
        {
            return null;
        }
    }

    private static byte[]? TryLoadFromShell(string? appUserModelId)
    {
        if (string.IsNullOrWhiteSpace(appUserModelId))
        {
            return null;
        }

        var hBitmap = IntPtr.Zero;
        try
        {
            var path = $"shell:AppsFolder\\{appUserModelId}";
            var iidShellItem = typeof(IShellItem).GUID;
            SHCreateItemFromParsingName(path, IntPtr.Zero, ref iidShellItem, out var shellItem);
            if (shellItem is not IShellItemImageFactory factory)
            {
                return null;
            }

            var size = new NativeSize { cx = 96, cy = 96 };
            var hr = factory.GetImage(size, SIIGBF.SIIGBF_RESIZETOFIT | SIIGBF.SIIGBF_ICONONLY, out hBitmap);
            if (hr != 0 || hBitmap == IntPtr.Zero)
            {
                return null;
            }

            using var bitmap = Image.FromHbitmap(hBitmap);
            using var ms = new MemoryStream();
            bitmap.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }
        catch
        {
            return null;
        }
        finally
        {
            if (hBitmap != IntPtr.Zero)
            {
                DeleteObject(hBitmap);
            }
        }
    }

    private static bool LooksLikeRasterImage(byte[] buffer)
    {
        if (buffer.Length < 8)
        {
            return false;
        }

        if (buffer[0] == 0x89 && buffer[1] == 0x50 && buffer[2] == 0x4E && buffer[3] == 0x47)
        {
            return true;
        }

        if (buffer[0] == 0xFF && buffer[1] == 0xD8)
        {
            return true;
        }

        if (buffer[0] == 0x47 && buffer[1] == 0x49 && buffer[2] == 0x46)
        {
            return true;
        }

        if (buffer[0] == 0x42 && buffer[1] == 0x4D)
        {
            return true;
        }

        if (buffer[0] == 0x00 && buffer[1] == 0x00 && buffer[2] == 0x01 && buffer[3] == 0x00)
        {
            return true;
        }

        return false;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        string pszPath,
        IntPtr pbc,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize
    {
        public int cx;
        public int cy;
    }

    [Flags]
    private enum SIIGBF
    {
        SIIGBF_RESIZETOFIT = 0x00,
        SIIGBF_ICONONLY = 0x10,
    }

    [ComImport]
    [Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
    }

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(NativeSize size, SIIGBF flags, out IntPtr phbm);
    }
}
