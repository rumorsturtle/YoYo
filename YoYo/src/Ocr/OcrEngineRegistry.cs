using System;
using System.Collections.Generic;

namespace YoYo.Ocr
{
    /// <summary>Список доступных движков распознавания. Меню в трее строится из него.</summary>
    internal sealed class OcrEngineRegistry
    {
        private readonly IOcrEngine[] engines;

        public OcrEngineRegistry(Func<string> getTesseractDir)
        {
            engines = new IOcrEngine[]
            {
                new WindowsOcrEngine(),
                new TesseractOcrEngine(getTesseractDir)
            };
        }

        public IReadOnlyList<IOcrEngine> All
        {
            get { return engines; }
        }

        /// <summary>Движок по идентификатору; для неизвестного идентификатора — встроенный Windows OCR.</summary>
        public IOcrEngine Get(string id)
        {
            foreach (IOcrEngine engine in engines)
            {
                if (engine.Id == id) return engine;
            }
            return engines[0];
        }
    }
}
