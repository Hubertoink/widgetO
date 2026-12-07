using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Jugendhaus {
    internal static class DesktopBackground {
        private const string ImageName = "Bildschirmhintergrund-JHHochstaett-PC.jpg";

        public static void Ensure(string folder) {
            var desktop = (IDesktopWallpaper)new DesktopWallpaper();
            try { Ensure(folder, desktop); }
            finally { Marshal.ReleaseComObject(desktop); }
        }

        internal static void Ensure(string folder, IDesktopWallpaper desktop) {
            string path = Path.Combine(folder, ImageName);
            byte[] image;
            using (var stream = typeof(DesktopBackground).Assembly.GetManifestResourceStream(ImageName))
            using (var buffer = new MemoryStream()) {
                if (stream == null) throw new FileNotFoundException("Das Jugendhaus-Hintergrundbild fehlt.", ImageName);
                stream.CopyTo(buffer);
                image = buffer.ToArray();
            }

            var file = new FileInfo(path);
            bool restoreFile = !file.Exists || file.Length != image.Length || !File.ReadAllBytes(path).SequenceEqual(image);
            if (restoreFile) {
                Directory.CreateDirectory(folder);
                string temp = Path.Combine(folder, Path.GetRandomFileName());
                try {
                    File.WriteAllBytes(temp, image);
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                } finally { File.Delete(temp); }
            }

            // A null monitor asks Windows for the common image. A slideshow or
            // different per-monitor wallpapers return S_FALSE and an empty path.
            int result = desktop.GetWallpaper(null, out string current);
            if (restoreFile || result != 0 || !string.Equals(path, current, StringComparison.OrdinalIgnoreCase))
                desktop.SetWallpaper(null, path);
        }

        [ComImport, Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")]
        private class DesktopWallpaper { }

        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IDesktopWallpaper {
            void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string path);
            [PreserveSig]
            int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] out string path);
        }
    }
}
