using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace TiffBwConverter.Core.Tiff
{
    /// <summary>
    /// Lesezugriff auf eine (mehrseitige) TIFF-Datei.
    /// Die Datei wird vollständig in den Speicher gelesen, damit sie nicht gesperrt bleibt.
    /// Nicht threadsicher: pro Thread eine eigene Instanz verwenden.
    /// </summary>
    public sealed class TiffDocument : IDisposable
    {
        private readonly MemoryStream _stream;
        private readonly Image _image;
        private readonly object _sync = new object();

        public string FilePath { get; }
        public int PageCount { get; }

        public TiffDocument(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) throw new ArgumentNullException(nameof(filePath));
            FilePath = filePath;
            _stream = new MemoryStream(File.ReadAllBytes(filePath));
            try
            {
                _image = Image.FromStream(_stream, false, false);
                PageCount = _image.GetFrameCount(FrameDimension.Page);
            }
            catch
            {
                _stream.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Liefert eine Kopie der Seite <paramref name="index"/> (0-basiert) als 32-Bit-Bitmap
        /// mit der Auflösung (DPI) der Originalseite. Der Aufrufer muss das Bitmap freigeben.
        /// </summary>
        public Bitmap GetPage(int index)
        {
            if (index < 0 || index >= PageCount) throw new ArgumentOutOfRangeException(nameof(index));
            lock (_sync)
            {
                _image.SelectActiveFrame(FrameDimension.Page, index);
                float dpiX = _image.HorizontalResolution, dpiY = _image.VerticalResolution;
                var copy = new Bitmap(_image.Width, _image.Height, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(copy))
                {
                    g.Clear(Color.White);
                    // 1:1-Kopie ohne Glättung
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(_image, new Rectangle(0, 0, copy.Width, copy.Height));
                }
                copy.SetResolution(dpiX > 0 ? dpiX : 96f, dpiY > 0 ? dpiY : 96f);
                return copy;
            }
        }

        /// <summary>Größe und Auflösung einer Seite, ohne sie zu kopieren.</summary>
        public string DescribePage(int index)
        {
            lock (_sync)
            {
                _image.SelectActiveFrame(FrameDimension.Page, index);
                return string.Format("{0} × {1} px, {2:0} dpi, {3}",
                    _image.Width, _image.Height, _image.HorizontalResolution, _image.PixelFormat);
            }
        }

        public void Dispose()
        {
            _image.Dispose();
            _stream.Dispose();
        }
    }
}
