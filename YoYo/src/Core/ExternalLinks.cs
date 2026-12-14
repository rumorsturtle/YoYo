using System;
using System.Diagnostics;

namespace YoYo.Core
{
    /// <summary>Открытие ссылок и папок во внешней программе (браузер, Проводник).</summary>
    internal static class ExternalLinks
    {
        /// <summary>Открывает адрес или папку. Возвращает false, если не получилось (ошибка попадает в журнал).</summary>
        public static bool TryOpen(string target)
        {
            try
            {
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
                return false;
            }
        }
    }
}
