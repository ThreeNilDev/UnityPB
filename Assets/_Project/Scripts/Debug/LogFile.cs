using System;
using System.IO;
using System.Text;
using UnityEngine;

/*
 * Copies the console to a text file, so a long unattended run of bot matches
 * can be read back afterwards. One file per session, named by when it
 * started, in a Logs folder under Application.persistentDataPath:
 *
 *   Editor:   %USERPROFILE%\AppData\LocalLow\<Company>\<Product>\Logs
 *   Android:  Android/data/<package>/files/Logs  (reachable over USB)
 *
 * The full path is printed when the file opens, and shown in Debug → Match.
 *
 * Stack traces are kept for warnings and errors only; on ordinary logs they
 * are noise. Writes are buffered and flushed every second, and when the app
 * is paused or closed, rather than per line, which would hit a phone's
 * storage hard. Old files beyond keepFiles are deleted.
 *
 * Editor and development builds only.
 */
public class LogFile : MonoBehaviour
{
    [SerializeField]
    private bool writeInEditor = true;

    [SerializeField]
    private float flushInterval = 1f;

    [Tooltip("How many session files to keep. The oldest are deleted when a new one starts.")]
    [SerializeField]
    private int keepFiles = 20;

    private readonly object gate = new object();
    private StreamWriter writer;
    private float nextFlush;

    public static string CurrentPath { get; private set; }

    private void Awake()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Application.isEditor && !writeInEditor)
        {
            enabled = false;
            return;
        }

        Open();
#else
        enabled = false;
#endif
    }

    // Threaded: logs from any thread arrive here, hence the lock around the writer.
    private void OnEnable() => Application.logMessageReceivedThreaded += Write;

    private void OnDisable()
    {
        Application.logMessageReceivedThreaded -= Write;
        Flush();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextFlush)
            return;

        nextFlush = Time.unscaledTime + flushInterval;
        Flush();
    }

    // Android can kill a backgrounded app without OnApplicationQuit.
    private void OnApplicationPause(bool paused)
    {
        if (paused)
            Flush();
    }

    private void OnDestroy() => Close();

    private void Open()
    {
        try
        {
            string folder = Path.Combine(Application.persistentDataPath, "Logs");
            Directory.CreateDirectory(folder);
            DeleteOldest(folder);

            CurrentPath = Path.Combine(folder, $"session_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.log");
            writer = new StreamWriter(CurrentPath, false, Encoding.UTF8);
            writer.WriteLine($"{Application.productName} {Application.version}  ·  {SystemInfo.deviceModel}  ·  {DateTime.Now}");
            writer.WriteLine();
        }
        catch (Exception ex)
        {
            CurrentPath = null;
            writer = null;
            enabled = false;
            Debug.LogWarning($"{name}: couldn't open a log file, so logs only go to the console. {ex.Message}", this);
            return;
        }

        Debug.Log($"Logging to {CurrentPath}");
    }

    private void Write(string message, string stackTrace, LogType type)
    {
        lock (gate)
        {
            if (writer == null)
                return;

            writer.Write('[');
            writer.Write(DateTime.Now.ToString("HH:mm:ss.fff"));
            writer.Write("] ");

            if (type != LogType.Log)
            {
                writer.Write(type.ToString().ToUpperInvariant());
                writer.Write(": ");
            }

            writer.WriteLine(message);

            if (type != LogType.Log && !string.IsNullOrEmpty(stackTrace))
                writer.WriteLine(stackTrace);
        }
    }

    private void Flush()
    {
        lock (gate)
            writer?.Flush();
    }

    private void Close()
    {
        lock (gate)
        {
            writer?.Flush();
            writer?.Dispose();
            writer = null;
        }
    }

    /// Makes room for the new file, so a phone left running bot matches for
    /// days doesn't fill up with logs.
    private void DeleteOldest(string folder)
    {
        string[] files = Directory.GetFiles(folder, "session_*.log");
        if (files.Length < keepFiles)
            return;

        // The timestamp in the name sorts oldest first.
        Array.Sort(files, StringComparer.Ordinal);

        for (int i = 0; i <= files.Length - keepFiles; i++)
            File.Delete(files[i]);
    }
}
