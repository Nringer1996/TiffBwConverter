using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TiffBwConverter.App
{
    /// <summary>
    /// Bildanzeige mit zwei Modi: „Einpassen“ (ganze Seite sichtbar) und „100 %“ (Pixel 1:1, scrollbar).
    /// Die Scrollposition kann mit einem zweiten Viewer synchronisiert werden.
    /// </summary>
    internal sealed class ImageViewer : Panel
    {
        private Image _image;
        private bool _fitToWindow = true;
        private bool _syncing;

        public ImageViewer()
        {
            DoubleBuffered = true;
            AutoScroll = true;
            BackColor = Color.FromArgb(64, 64, 64);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.Selectable, true);
        }

        /// <summary>Partner-Viewer, dessen Scrollposition mitgeführt wird.</summary>
        public ImageViewer SyncPartner { get; set; }

        /// <summary>Angezeigtes Bild. Der Viewer übernimmt KEINE Verantwortung für Dispose.</summary>
        public Image Image
        {
            get { return _image; }
            set { _image = value; UpdateScrollSize(); Invalidate(); }
        }

        public bool FitToWindow
        {
            get { return _fitToWindow; }
            set { _fitToWindow = value; UpdateScrollSize(); Invalidate(); }
        }

        private void UpdateScrollSize()
        {
            AutoScrollMinSize = (_fitToWindow || _image == null) ? Size.Empty : _image.Size;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_image == null) return;

            Graphics g = e.Graphics;
            if (_fitToWindow)
            {
                Rectangle area = ClientRectangle;
                area.Inflate(-4, -4);
                if (area.Width <= 0 || area.Height <= 0) return;
                float scale = Math.Min((float)area.Width / _image.Width, (float)area.Height / _image.Height);
                int w = (int)(_image.Width * scale), h = (int)(_image.Height * scale);
                var dest = new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
                // Hochwertige Verkleinerung: feine Strukturen werden als Grauton sichtbar statt zu verschwinden
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(_image, dest);
            }
            else
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(_image, new Rectangle(AutoScrollPosition.X, AutoScrollPosition.Y, _image.Width, _image.Height));
            }
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            Invalidate();
            SyncScroll();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Invalidate();
            SyncScroll();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Focus(); // Mausrad funktioniert ohne vorheriges Klicken
        }

        private void SyncScroll()
        {
            if (SyncPartner == null || _syncing) return;
            _syncing = true;
            try
            {
                // Getter liefert negative Werte, Setter erwartet positive
                SyncPartner._syncing = true;
                SyncPartner.AutoScrollPosition = new Point(-AutoScrollPosition.X, -AutoScrollPosition.Y);
                SyncPartner.Invalidate();
            }
            finally
            {
                SyncPartner._syncing = false;
                _syncing = false;
            }
        }
    }
}
