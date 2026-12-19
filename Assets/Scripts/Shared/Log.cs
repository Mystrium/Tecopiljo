using System;

// One logger for code that must work both in Unity and in plain .NET (tests).
public static class Log {
#if UNITY_5_3_OR_NEWER
    public static void Info(string msg)  { UnityEngine.Debug.Log(msg); }
    public static void Warn(string msg)  { UnityEngine.Debug.LogWarning(msg); }
    public static void Error(string msg) { UnityEngine.Debug.LogError(msg); }
#else
    public static bool silent = true; // tests: keep the output clean
    public static void Info(string msg)  { if (!silent) Console.WriteLine(msg); }
    public static void Warn(string msg)  { if (!silent) Console.WriteLine("WARN " + msg); }
    public static void Error(string msg) { if (!silent) Console.WriteLine("ERROR " + msg); }
#endif
}