using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace StutterSherlock.Core;

/// <summary>Only reversible Windows settings. Drivers are never touched.</summary>
public static class Fixer
{
    private const string Plan = "7b1d6c2e-5a4f-4d0b-9c1a-2f6e8b3a9d10";
    private const string DvrKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\GameDVR";
    public static readonly string UndoFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StutterSherlock", "undo.cmd");

    private static (bool Ok, string Text) Run(string file, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(file, args)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        string text = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode == 0, text);
    }

    private static string ActivePlan() =>
        Regex.Match(Run("powercfg", "/getactivescheme").Text, "[0-9a-fA-F-]{36}").Value;

    private static bool DvrOn => Registry.GetValue(DvrKey, "AppCaptureEnabled", 0) is 1;

    public static List<string> Available()
    {
        var list = new List<string>();
        if (!ActivePlan().Equals(Plan, StringComparison.OrdinalIgnoreCase))
            list.Add("Use a high performance power plan with USB and PCIe power saving off (helps audio crackle and freezes; uses more power)");
        if (DvrOn) list.Add("Turn off Xbox background game capture");
        return list;
    }

    public static bool CreateRestorePoint() => Run("powershell",
        "-NoProfile -Command \"try { Checkpoint-Computer -Description 'StutterSherlock' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop -WarningAction Stop } catch { exit 1 }\"").Ok;

    public static string Apply()
    {
        var done = new List<string>();
        var undo = new List<string> { "@echo off" };
        string old = ActivePlan();
        Directory.CreateDirectory(Path.GetDirectoryName(UndoFile)!);

        if (old.Length > 0 && !old.Equals(Plan, StringComparison.OrdinalIgnoreCase))
        {
            // A separate copy, so the user's own plan stays unchanged
            Run("powercfg", $"/delete {Plan}");
            if (Run("powercfg", $"/duplicatescheme SCHEME_MIN {Plan}").Ok || Run("powercfg", $"/duplicatescheme {old} {Plan}").Ok)
            {
                Run("powercfg", $"/changename {Plan} \"Stutter Sherlock\"");
                Run("powercfg", $"/setacvalueindex {Plan} 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0");
                Run("powercfg", $"/setacvalueindex {Plan} SUB_PCIEXPRESS ASPM 0");
                if (Run("powercfg", $"/setactive {Plan}").Ok)
                {
                    undo.Add($"powercfg /setactive {old}");
                    undo.Add($"powercfg /delete {Plan}");
                    done.Add("Power plan changed");
                }
            }
        }
        if (DvrOn)
        {
            Registry.SetValue(DvrKey, "AppCaptureEnabled", 0, RegistryValueKind.DWord);
            undo.Add($"reg add \"{DvrKey}\" /v AppCaptureEnabled /t REG_DWORD /d 1 /f");
            done.Add("Game capture turned off");
        }
        if (done.Count == 0) return "Nothing could be changed on this PC.";
        File.WriteAllLines(UndoFile, undo);
        Storage.Log("Fix: " + string.Join(", ", done));
        return string.Join("\n", done) + $"\n\nRestart your PC, then measure again.\nTo undo, run: {UndoFile}";
    }
}
