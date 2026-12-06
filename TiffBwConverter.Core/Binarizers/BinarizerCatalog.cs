using System.Collections.Generic;

namespace TiffBwConverter.Core.Binarizers
{
    /// <summary>Liste aller verfügbaren Verfahren mit Standardparametern.</summary>
    public static class BinarizerCatalog
    {
        public static IList<IBinarizer> CreateAll()
        {
            return new List<IBinarizer>
            {
                new SauvolaBinarizer(),
                new BradleyBinarizer(),
                new OtsuBinarizer(),
                new FixedThresholdBinarizer(),
                new FloydSteinbergBinarizer(),
                new AtkinsonBinarizer(),
            };
        }
    }
}
