using System;
using System.Windows.Forms;
using YoYo.Interop;

namespace YoYo.Hotkeys
{
    /// <summary>Невидимое окно, которое принимает глобальную горячую клавишу.</summary>
    internal sealed class HotkeyListener : NativeWindow, IDisposable
    {
        private const int HotkeyId = 0x594F;

        public event Action Pressed;

        public HotkeyListener()
        {
            CreateHandle(new CreateParams());
        }

        /// <summary>Занимает клавишу. Возвращает false, если она уже занята другой программой.</summary>
        public bool Register(HotkeySpec spec)
        {
            Unregister();
            if (spec == null || !spec.IsValid) return false;
            return Win32.RegisterHotKey(Handle, HotkeyId, spec.Modifiers | Win32.MOD_NOREPEAT, spec.Vk);
        }

        public void Unregister()
        {
            if (Handle != IntPtr.Zero) Win32.UnregisterHotKey(Handle, HotkeyId);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32.WM_HOTKEY && m.WParam.ToInt64() == HotkeyId)
            {
                var handler = Pressed;
                if (handler != null) handler();
                return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Handle == IntPtr.Zero) return;
            Unregister();
            DestroyHandle();
        }
    }
}
