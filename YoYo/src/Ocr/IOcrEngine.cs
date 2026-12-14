using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Ocr
{
    /// <summary>
    /// Один движок распознавания. Подготовку картинки (поля, увеличение, негатив) и склейку строк в абзацы
    /// делает общий OcrPipeline, поэтому движок отвечает только за «картинка → строки с координатами».
    /// Чтобы подключить новый движок, достаточно реализовать этот интерфейс и добавить его в OcrEngineRegistry.
    /// </summary>
    internal interface IOcrEngine
    {
        /// <summary>Постоянный идентификатор (см. ServiceIds), хранится в настройках.</summary>
        string Id { get; }

        /// <summary>Название для меню.</summary>
        string Name { get; }

        /// <summary>Наибольшая сторона картинки в пикселях, которую движок принимает.</summary>
        int MaxImageDimension { get; }

        /// <summary>Распознаёт уже подготовленную картинку. Вызывается не в потоке интерфейса.</summary>
        Task<List<TextLine>> RecognizeAsync(Bitmap prepared, CancellationToken ct);

        /// <summary>Заранее готовит движок к работе (пока пользователь обводит текст). Не должна бросать исключений.</summary>
        void WarmUp();
    }
}
