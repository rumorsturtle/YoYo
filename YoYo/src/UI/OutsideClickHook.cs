using System;
using System.Windows.Forms;
using YoYo.Core;
using YoYo.Interop;

namespace YoYo.UI
{
    /// <summary>
    /// Следит за кликами мыши по всему экрану и сообщает, если клик пришёлся мимо окна.
    /// Клик не блокируется — он доходит до того окна, по которому пользователь нажал.
    /// Действует только пока объект жив: окно перевода создаёт его при показе и освобождает при закрытии.
    /// </summary>
    internal sealed class OutsideClickHook : IDisposable
    {
        private readonly Control owner;
        private readonly Action onOutsideClick;
        private readonly Win32.LowLevelMouseProc callback;   // ссылка нужна, чтобы сборщик мусора не удалил делегат
        private IntPtr hookHandle = IntPtr.Zero;

        public OutsideClickHook(Control owner, Action onOutsideClick)
        {
            this.owner = owner;
            this.onOutsideClick = onOutsideClick;
            callback = OnMouseEvent;
        }

        public bool IsInstalled
        {
            get { return hookHandle != IntPtr.Zero; }
        }

        public bool Install()
        {
            if (hookHandle != IntPtr.Zero) return true;
            try
            {
                hookHandle = Win32.SetWindowsHookEx(Win32.WH_MOUSE_LL, callback, Win32.GetModuleHandle(null), 0);
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
                hookHandle = IntPtr.Zero;
            }
            return hookHandle != IntPtr.Zero;
        }

        private IntPtr OnMouseEvent(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int message = wParam.ToInt32();
                if (message == Win32.WM_LBUTTONDOWN || message == Win32.WM_RBUTTONDOWN || message == Win32.WM_MBUTTONDOWN)
                {
                    try
                    {
                        int x, y;
                        Win32.ReadHookPoint(lParam, out x, out y);
                        if (owner.IsHandleCreated && !owner.IsDisposed && !owner.Bounds.Contains(x, y))
                            owner.BeginInvoke(onOutsideClick);
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex);
                    }
                }
            }
            return Win32.CallNextHookEx(hookHandle, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (hookHandle == IntPtr.Zero) return;
            Win32.UnhookWindowsHookEx(hookHandle);
            hookHandle = IntPtr.Zero;
        }
    }
}
