using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace InsomniaWatch.UI;

public sealed record AppPalette(
    bool IsDark,
    Color WindowBg,
    Color SurfaceBg,
    Color CardBg,
    Color InputBg,
    Color TextPrimary,
    Color TextSecondary,
    Color Border,
    Color Accent,
    Color SuccessBg,
    Color SuccessFg,
    Color WarningBg,
    Color WarningFg,
    Color DangerBg,
    Color DangerFg);

public static class ThemeHelper
{
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
    private const int DwmwaUseImmersiveDarkMode = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static bool IsSystemDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            if (value is int intVal)
            {
                return intVal == 0;
            }
        }
        catch
        {
        }

        return false;
    }

    public static AppPalette GetCurrentPalette()
    {
        if (IsSystemDarkMode())
        {
            return new AppPalette(
                IsDark: true,
                WindowBg: Color.FromArgb(28, 30, 36),
                SurfaceBg: Color.FromArgb(37, 40, 48),
                CardBg: Color.FromArgb(44, 48, 58),
                InputBg: Color.FromArgb(24, 26, 31),
                TextPrimary: Color.FromArgb(241, 245, 249),
                TextSecondary: Color.FromArgb(169, 177, 191),
                Border: Color.FromArgb(63, 69, 82),
                Accent: Color.FromArgb(59, 130, 246),
                SuccessBg: Color.FromArgb(22, 56, 42),
                SuccessFg: Color.FromArgb(74, 222, 128),
                WarningBg: Color.FromArgb(64, 46, 18),
                WarningFg: Color.FromArgb(251, 191, 36),
                DangerBg: Color.FromArgb(66, 27, 32),
                DangerFg: Color.FromArgb(248, 113, 113));
        }

        return new AppPalette(
            IsDark: false,
            WindowBg: Color.FromArgb(243, 245, 248),
            SurfaceBg: Color.White,
            CardBg: Color.FromArgb(248, 250, 252),
            InputBg: Color.White,
            TextPrimary: Color.FromArgb(17, 24, 39),
            TextSecondary: Color.FromArgb(75, 85, 99),
            Border: Color.FromArgb(209, 213, 219),
            Accent: Color.FromArgb(37, 99, 235),
            SuccessBg: Color.FromArgb(220, 252, 231),
            SuccessFg: Color.FromArgb(22, 101, 52),
            WarningBg: Color.FromArgb(254, 243, 199),
            WarningFg: Color.FromArgb(146, 64, 14),
            DangerBg: Color.FromArgb(254, 226, 226),
            DangerFg: Color.FromArgb(153, 27, 27));
    }

    public static void ApplyTitleBarTheme(Form form, bool isDark)
    {
        if (!form.IsHandleCreated)
        {
            return;
        }

        int darkFlag = isDark ? 1 : 0;
        int hr = DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkMode, ref darkFlag, sizeof(int));
        if (hr != 0)
        {
            _ = DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkModeBefore20H1, ref darkFlag, sizeof(int));
        }
    }
}
