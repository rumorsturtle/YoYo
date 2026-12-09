using System.Drawing;

namespace YoYo.Core
{
    internal sealed class ColorScheme
    {
        public static readonly ColorScheme[] All =
        {
            new ColorScheme("Белый фон, чёрный текст", Color.White, Color.Black),
            new ColorScheme("Чёрный фон, белый текст", Color.Black, Color.White),
            new ColorScheme("Светлый фон, чёрный текст", Color.FromArgb(232, 232, 232), Color.FromArgb(20, 20, 20)),
            new ColorScheme("Тёмный фон, белый текст", Color.FromArgb(45, 45, 48), Color.FromArgb(240, 240, 240))
        };

        public readonly string Name;
        public readonly Color Back;
        public readonly Color Fore;

        private ColorScheme(string name, Color back, Color fore)
        {
            Name = name;
            Back = back;
            Fore = fore;
        }
    }
}
