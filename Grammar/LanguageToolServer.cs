using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Sufler.Core;
using Sufler.Native;

namespace Sufler.Grammar;

// Runs the LanguageTool HTTP server (localhost only) as a hidden child process.
internal sealed class LanguageToolServer : IDisposable
{
    private const int MaxLoggedLines = 40;
    private Process? _process;
    private IntPtr _job;
    private int _loggedLines;

    public int Port { get; private set; }

    public bool HasExited => _process == null || _process.HasExited;

    public void Start(string javaPath, string jarPath, int memoryMb)
    {
        Port = FindFreePort();
        var startInfo = new ProcessStartInfo(javaPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(jarPath)!
        };
        startInfo.ArgumentList.Add($"-Xmx{memoryMb}m");
        startInfo.ArgumentList.Add("-cp");
        startInfo.ArgumentList.Add(jarPath);
        startInfo.ArgumentList.Add("org.languagetool.server.HTTPServer");
        startInfo.ArgumentList.Add("--port");
        startInfo.ArgumentList.Add(Port.ToString(CultureInfo.InvariantCulture));
        var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Java process did not start");
        process.OutputDataReceived += OnOutput;
        process.ErrorDataReceived += OnOutput;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        _process = process;
        AttachToJob(process);
        Log.Info($"LanguageTool server starting on port {Port}, pid {process.Id}");
    }

    public void Dispose()
    {
        try
        {
            if (_process != null && !_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            Log.Warn($"Failed to stop LanguageTool: {ex.Message}");
        }
        _process?.Dispose();
        _process = null;
        if (_job != IntPtr.Zero)
        {
            NativeMethods.CloseHandle(_job);
            _job = IntPtr.Zero;
        }
    }

    // Only the startup lines are logged: later output may relate to checked texts.
    private void OnOutput(object sender, DataReceivedEventArgs e)
    {
        if (e.Data != null && _loggedLines < MaxLoggedLines)
        {
            _loggedLines++;
            Log.Info("LanguageTool: " + e.Data);
        }
    }

    // The job kills Java automatically if Sufler exits or crashes.
    private void AttachToJob(Process process)
    {
        _job = NativeMethods.CreateJobObject(IntPtr.Zero, null);
        if (_job == IntPtr.Zero)
        {
            return;
        }
        var info = new NativeMethods.JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
        info.BasicLimitInformation.LimitFlags = NativeMethods.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        var size = (uint)Marshal.SizeOf<NativeMethods.JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
        var configured = NativeMethods.SetInformationJobObject(_job, NativeMethods.JobObjectExtendedLimitInformation, ref info, size);
        if (!configured || !NativeMethods.AssignProcessToJobObject(_job, process.Handle))
        {
            Log.Warn($"Could not attach LanguageTool to a job object, error {Marshal.GetLastWin32Error()}");
        }
    }

    private static int FindFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
