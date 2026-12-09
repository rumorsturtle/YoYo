using System;
using System.Text;
using System.Text.Json.Serialization;
using System.Windows.Forms;
using YoYo.Interop;

namespace YoYo.Hotkeys
{
    /// <summary>Клавиша запуска: основная клавиша (Vk) + модификаторы (Ctrl/Alt/Shift).</summary>
    internal sealed class HotkeySpec : IEquatable<HotkeySpec>
    {
        public static readonly HotkeySpec[] Presets =
        {
            new HotkeySpec(0, Win32.VK_OEM_3),
            new HotkeySpec(Win32.MOD_ALT, Win32.VK_OEM_3),
            new HotkeySpec(Win32.MOD_CONTROL, Win32.VK_OEM_3)
        };

        public uint Modifiers { get; set; }
        public uint Vk { get; set; }

        public HotkeySpec()
        {
        }

        public HotkeySpec(uint modifiers, uint vk)
        {
            Modifiers = modifiers;
            Vk = vk;
        }

        [JsonIgnore]
        public bool IsValid
        {
            get { return Vk != 0; }
        }

        /// <summary>Клавиши, которые без Ctrl/Alt нельзя занимать: они перестали бы печататься или работать.</summary>
        public static bool NeedsModifier(Keys key)
        {
            if (key >= Keys.A && key <= Keys.Z) return true;
            if (key >= Keys.D0 && key <= Keys.D9) return true;
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return true;
            switch (key)
            {
                case Keys.Space:
                case Keys.Back:
                case Keys.Tab:
                case Keys.Delete:
                case Keys.Left:
                case Keys.Right:
                case Keys.Up:
                case Keys.Down:
                case Keys.Home:
                case Keys.End:
                case Keys.PageUp:
                case Keys.PageDown:
                    return true;
                default:
                    return false;
            }
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            if ((Modifiers & Win32.MOD_CONTROL) != 0) sb.Append("Ctrl + ");
            if ((Modifiers & Win32.MOD_ALT) != 0) sb.Append("Alt + ");
            if ((Modifiers & Win32.MOD_SHIFT) != 0) sb.Append("Shift + ");
            sb.Append(KeyName((Keys)Vk));
            return sb.ToString();
        }

        private static string KeyName(Keys key)
        {
            switch (key)
            {
                case Keys.Oemtilde: return "Ё";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "=";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                default:
                    string name = key.ToString();
                    if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) return name.Substring(1);
                    return name;
            }
        }

        public bool Equals(HotkeySpec other)
        {
            return other != null && other.Modifiers == Modifiers && other.Vk == Vk;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as HotkeySpec);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Modifiers, Vk);
        }
    }
}
