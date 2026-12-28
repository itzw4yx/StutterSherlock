using System.IO;
using System.Text.Json;
using StutterSherlock.Models;

namespace StutterSherlock.Core;

public static class Storage
{
    private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StutterSherlock");

    private static void Write(string name, string text, bool append = false)
    {
        try
        {
            string path = Path.Combine(Root, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (append) File.AppendAllText(path, text); else File.WriteAllText(path, text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public static void Log(string text) => Write("log.txt", $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {text}{Environment.NewLine}", true);

    public static void SaveSession(string summary, IReadOnlyList<StutterEvent> events) =>
        Write($@"sessions\{DateTime.Now:yyyyMMdd-HHmmss}.json",
            JsonSerializer.Serialize(new { summary, events }, new JsonSerializerOptions { WriteIndented = true }));

    public static void SaveEnglish(bool english) => Write("language.txt", english ? "en" : "tr");

    public static bool LoadEnglish()
    {
        string path = Path.Combine(Root, "language.txt");
        return File.Exists(path) && File.ReadAllText(path) == "en";
    }
}
