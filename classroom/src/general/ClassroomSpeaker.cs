using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;

/// <summary>
///   One private pipe per utterance. Closing it stops both recognition and speech.
///   Questions may include the game viewport captured before the guide opened.
/// </summary>
public sealed class ClassroomSpeaker : IDisposable
{
    private Process? process;
    private Task<string?>? pending;

    public event Action<string, string>? Message;

    public bool Busy => process != null;

    /// <summary>
    ///   Start one request without putting any questions or game data on the command line.
    /// </summary>
    public void Start(string action, string text, Dictionary<string, object>? state = null, byte[]? picture = null)
    {
        Stop();
        var home = System.Environment.GetEnvironmentVariable("THRIVE_LESSON_HOME");
        if (string.IsNullOrEmpty(home))
            return;

        var start = new ProcessStartInfo(Path.Combine(home, ".tools", "voice", "Scripts", "python.exe"))
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            WorkingDirectory = Path.Combine(home, "mentor"),
        };
        start.ArgumentList.Add("-X");
        start.ArgumentList.Add("utf8");
        start.ArgumentList.Add("guide.py");

        try
        {
            process = Process.Start(start) ?? throw new IOException();
            process.StandardInput.WriteLine(JsonConvert.SerializeObject(new { action, text, state, picture }));
            process.StandardInput.Close();
            pending = process.StandardOutput.ReadLineAsync();
        }
        catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Stop();
            Message?.Invoke("error", Localization.Translate("GUIDE_UNAVAILABLE"));
        }
    }

    /// <summary>
    ///   Dispatch completed status lines on the game thread, without waiting for audio or the network.
    /// </summary>
    public void Poll()
    {
        if (process == null || pending?.IsCompleted != true)
            return;

        if (!pending.IsCompletedSuccessfully || pending.Result == null)
        {
            Stop();
            return;
        }

        var line = pending.Result;
        pending = process.StandardOutput.ReadLineAsync();
        try
        {
            var data = JsonConvert.DeserializeObject<Dictionary<string, string>>(line);
            if (data != null && data.TryGetValue("event", out var kind) && data.TryGetValue("text", out var text))
                Message?.Invoke(kind, text);
        }
        catch (JsonException)
        {
            Message?.Invoke("error", Localization.Translate("GUIDE_UNAVAILABLE"));
        }
    }

    public void Stop()
    {
        pending = null;
        if (process == null)
            return;

        try
        {
            if (!process.HasExited)
                process.Kill();
        }
        catch (InvalidOperationException)
        {
            // Already exited.
        }
        finally
        {
            process.Dispose();
            process = null;
        }
    }

    public void Dispose()
    {
        Stop();
    }
}
