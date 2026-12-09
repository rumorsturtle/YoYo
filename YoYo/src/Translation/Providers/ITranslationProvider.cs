using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Translation.Providers
{
    /// <summary>Один сервис перевода. Чтобы подключить новый, достаточно реализовать этот интерфейс.</summary>
    internal interface ITranslationProvider
    {
        string Name { get; }

        Task<string> TranslateAsync(string text, CancellationToken ct);
    }
}
