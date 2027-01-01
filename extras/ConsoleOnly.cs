// Copyright (C) 2027 xrl2004
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

// Optional wrapper for an existing, trusted per-user startup shortcut.
class ConsoleOnly {
    [DllImport("kernel32.dll")] static extern uint WTSGetActiveConsoleSessionId();
    static bool Allow(int session, uint active) {
        return session > 0 && session == (int)active;
    }
    [STAThread] static int Main(string[] args) {
        if (args.Length != 1) return 2;
        if (args[0] == "selftest")
            return Allow(1,1) && !Allow(2,1) && !Allow(0,0) && !Allow(1,uint.MaxValue) ? 0 : 1;
        if (!Allow(Process.GetCurrentProcess().SessionId, WTSGetActiveConsoleSessionId())) return 0;
        try {
            string file = args[0];
            if (!System.Text.RegularExpressions.Regex.IsMatch(file, @"^[a-zA-Z]:\\") ||
                !String.Equals(Path.GetExtension(file), ".lnk", StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(file)) return 3;
            Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
            return 0;
        } catch { return 4; }
    }
}
