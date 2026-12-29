using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace StutterSherlock.Core;

/// <summary>Yalnızca geri alınabilir güç ve kayıt ayarlarını değiştirir. Sürücüye dokunmaz.</summary>
public static class Fixer
{
    public sealed record PowerUndo(Guid Scheme, Guid Sub, Guid Setting, uint Value);
    public sealed class UndoData
    {
        public Guid? Plan { get; set; }
        public int? Dvr { get; set; }
        public List<PowerUndo> Power { get; set; } = new();
    }

    private static readonly Guid HighPerf = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    private static readonly (string Id, Guid Sub, Guid Setting)[] Settings =
    {
        ("usb", new("2a737441-1930-4402-8d77-b2bebba308a3"), new("48e6b7a6-50f5-4782-a5d4-53bb8f07e226")),
        ("pcie", new("501a4d13-42af-4429-9fd1-a8218c268e20"), new("ee12f906-d277-404b-b6da-e5fa1a576df5"))
    };
    private const string DvrKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\GameDVR";
    private static readonly string UndoPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StutterSherlock", "undo.json");

    [DllImport("powrprof.dll")] private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
    [DllImport("powrprof.dll")] private static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
    [DllImport("powrprof.dll")] private static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
    [DllImport("powrprof.dll")] private static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);

    private static Guid Active()
    {
        if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr p) != 0) return Guid.Empty;
        Guid scheme = Marshal.PtrToStructure<Guid>(p);
        Marshal.FreeHGlobal(p);
        return scheme;
    }

    public static string Title(string id) => id switch
    {
        "plan" => L.T("Güç planını Yüksek Performans yap", "Switch to the High performance power plan"),
        "usb" => L.T("USB seçmeli askıyı kapat (kulaklık cızırtısı)", "Disable USB selective suspend (headset crackle)"),
        "pcie" => L.T("PCIe güç tasarrufunu kapat", "Disable PCIe power saving"),
        _ => L.T("Xbox arka plan oyun kaydını kapat", "Turn off Xbox background capture")
    };

    public static List<string> Detect()
    {
        var list = new List<string>();
        Guid scheme = Active();
        if (scheme != HighPerf) list.Add("plan");
        foreach (var s in Settings)
        {
            Guid sub = s.Sub, setting = s.Setting;
            if (PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out uint v) == 0 && v != 0) list.Add(s.Id);
        }
        if (Registry.GetValue(DvrKey, "AppCaptureEnabled", 0) is 1) list.Add("dvr");
        return list;
    }

    private static UndoData Load() =>
        File.Exists(UndoPath) ? JsonSerializer.Deserialize<UndoData>(File.ReadAllText(UndoPath)) ?? new() : new();

    // Geri alma bilgisi her değişiklikten ÖNCE diske yazılır
    private static void Save(UndoData u)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(UndoPath)!);
        File.WriteAllText(UndoPath, JsonSerializer.Serialize(u));
    }

    public static string Apply(IReadOnlyList<string> ids)
    {
        UndoData undo = Load();
        var report = new List<string>();
        foreach (string id in ids)
        {
            bool ok = false;
            if (id == "plan")
            {
                undo.Plan ??= Active();
                Save(undo);
                Guid target = HighPerf;
                ok = PowerSetActiveScheme(IntPtr.Zero, ref target) == 0;
            }
            else if (id == "dvr")
            {
                undo.Dvr ??= 1;
                Save(undo);
                Registry.SetValue(DvrKey, "AppCaptureEnabled", 0, RegistryValueKind.DWord);
                ok = true;
            }
            else
            {
                var s = Settings.First(x => x.Id == id);
                Guid scheme = Active(), sub = s.Sub, setting = s.Setting;
                if (PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out uint old) == 0)
                {
                    if (!undo.Power.Any(p => p.Scheme == scheme && p.Setting == setting)) undo.Power.Add(new(scheme, sub, setting, old));
                    Save(undo);
                    ok = PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, 0) == 0
                         && PowerSetActiveScheme(IntPtr.Zero, ref scheme) == 0;
                }
            }
            report.Add($"{(ok ? "✔" : "✖")} {Title(id)}");
        }
        string text = string.Join("\n", report);
        Storage.Log("Fix:\n" + text);
        return text;
    }

    public static bool CanUndo => File.Exists(UndoPath);

    public static bool Undo()
    {
        UndoData u = Load();
        bool ok = true;
        foreach (PowerUndo p in u.Power)
        {
            Guid scheme = p.Scheme, sub = p.Sub, setting = p.Setting;
            ok &= PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, p.Value) == 0;
        }
        Guid plan = u.Plan ?? Active();
        ok &= PowerSetActiveScheme(IntPtr.Zero, ref plan) == 0;
        if (u.Dvr is int dvr) Registry.SetValue(DvrKey, "AppCaptureEnabled", dvr, RegistryValueKind.DWord);
        if (ok) File.Delete(UndoPath);
        Storage.Log("Undo: " + ok);
        return ok;
    }
}
