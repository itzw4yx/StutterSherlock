namespace StutterSherlock.Core;

public static class L
{
    public static bool English { get; set; }
    public static string T(string tr, string en) => English ? en : tr;
}
