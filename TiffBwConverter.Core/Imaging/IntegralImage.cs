namespace TiffBwConverter.Core.Imaging
{
    /// <summary>
    /// Summen- und Quadratsummen-Integralbild für schnelle Mittelwert-/Varianzberechnung
    /// in beliebigen Rechteckfenstern (O(1) pro Fenster). Grundlage der adaptiven Verfahren.
    /// </summary>
    internal sealed class IntegralImage
    {
        private readonly long[] _sum;
        private readonly long[] _sqSum;
        private readonly int _stride;
        private readonly int _width;
        private readonly int _height;

        public IntegralImage(GrayImage image, bool withSquares)
        {
            _width = image.Width;
            _height = image.Height;
            _stride = _width + 1;
            _sum = new long[_stride * (_height + 1)];
            _sqSum = withSquares ? new long[_stride * (_height + 1)] : null;

            var p = image.Pixels;
            for (int y = 0; y < _height; y++)
            {
                long rowSum = 0, rowSq = 0;
                int src = y * _width;
                int dst = (y + 1) * _stride + 1;
                int above = y * _stride + 1;
                for (int x = 0; x < _width; x++)
                {
                    int v = p[src + x];
                    rowSum += v;
                    _sum[dst + x] = _sum[above + x] + rowSum;
                    if (_sqSum != null)
                    {
                        rowSq += v * v;
                        _sqSum[dst + x] = _sqSum[above + x] + rowSq;
                    }
                }
            }
        }

        /// <summary>
        /// Liefert Summe, Quadratsumme und Pixelanzahl des Fensters mit Radius r um (x, y),
        /// am Bildrand abgeschnitten.
        /// </summary>
        public void Window(int x, int y, int r, out long sum, out long sqSum, out int count)
        {
            int x0 = x - r; if (x0 < 0) x0 = 0;
            int y0 = y - r; if (y0 < 0) y0 = 0;
            int x1 = x + r + 1; if (x1 > _width) x1 = _width;
            int y1 = y + r + 1; if (y1 > _height) y1 = _height;

            int a = y0 * _stride + x0, b = y0 * _stride + x1;
            int c = y1 * _stride + x0, d = y1 * _stride + x1;
            sum = _sum[d] - _sum[b] - _sum[c] + _sum[a];
            sqSum = _sqSum == null ? 0 : _sqSum[d] - _sqSum[b] - _sqSum[c] + _sqSum[a];
            count = (x1 - x0) * (y1 - y0);
        }
    }
}
