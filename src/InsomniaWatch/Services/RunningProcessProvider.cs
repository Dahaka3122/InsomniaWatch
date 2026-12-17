using System.Buffers;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using InsomniaWatch.Core.Models;

namespace InsomniaWatch.Services;

/// <summary>
/// Pobiera listę aktualnie uruchomionych aplikacji na potrzeby wygodnego wyboru w oknie wyjątków.
/// </summary>
public static class RunningProcessProvider
{
    private const uint GwOwner = 4;
    private const int MaxWindowTitleLength = 4096;

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    public static IReadOnlyList<RunningAppItem> GetRunningApps()
    {
        var windowTitlesByPid = CollectMainWindowTitlesByPid();
        var grouped = new Dictionary<string, (string ExeName, string? Title, int Count)>(StringComparer.OrdinalIgnoreCase);
        var processes = Process.GetProcesses();

        try
        {
            foreach (var process in processes)
            {
                try
                {
                    var rawName = process.ProcessName;
                    if (string.IsNullOrWhiteSpace(rawName) ||
                        string.Equals(rawName, "Idle", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(rawName, "System", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var exeName = rawName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                        ? rawName
                        : rawName + ".exe";

                    windowTitlesByPid.TryGetValue(process.Id, out var title);

                    if (grouped.TryGetValue(exeName, out var existing))
                    {
                        grouped[exeName] = (
                            existing.ExeName,
                            existing.Title ?? title,
                            existing.Count + 1);
                    }
                    else
                    {
                        grouped[exeName] = (exeName, title, 1);
                    }
                }
                catch (InvalidOperationException)
                {
                }
                catch (Win32Exception)
                {
                }
            }
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }

        return grouped.Values
            .Select(x => new RunningAppItem(x.ExeName, x.Title, x.Count))
            .OrderByDescending(x => !string.IsNullOrWhiteSpace(x.WindowTitle))
            .ThenBy(x => x.ExecutableName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static Dictionary<int, string> CollectMainWindowTitlesByPid()
    {
        var titlesByPid = new Dictionary<int, string>();
        EnumWindowsProc callback = (hWnd, lParam) =>
        {
            if (!IsWindowVisible(hWnd) || GetWindow(hWnd, GwOwner) != IntPtr.Zero)
            {
                return true;
            }

            _ = GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == 0 || pid > int.MaxValue || titlesByPid.ContainsKey((int)pid))
            {
                return true;
            }

            int length = GetWindowTextLength(hWnd);
            if (length <= 0)
            {
                return true;
            }

            int capacity = Math.Min(length, MaxWindowTitleLength) + 1;
            char[] buffer = ArrayPool<char>.Shared.Rent(capacity);
            try
            {
                int copied = GetWindowText(hWnd, buffer, capacity);
                if (copied > 0)
                {
                    var title = new string(buffer, 0, Math.Min(copied, capacity - 1)).Trim();
                    if (!string.IsNullOrWhiteSpace(title))
                    {
                        titlesByPid[(int)pid] = title;
                    }
                }
            }
            finally
            {
                ArrayPool<char>.Shared.Return(buffer);
            }

            return true;
        };

        _ = EnumWindows(callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return titlesByPid;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextLengthW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowText(IntPtr hWnd, [Out] char[] lpString, int nMaxCount);
}
