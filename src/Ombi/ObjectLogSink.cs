using System;
using System.IO;
using MediaStorage;
using Serilog.Core;
using Serilog.Events;

internal sealed class ObjectLogSink : ILogEventSink
{
    private readonly string _folder;
    private readonly object _sync = new();

    internal ObjectLogSink(string folder)
    {
        _folder = folder;
        MediaStore.CreateFolder(folder);
    }

    public void Emit(LogEvent logEvent)
    {
        lock (_sync)
        {
            var name = Path.Combine(_folder, $"log{logEvent.Timestamp:yyyyMMdd}.txt");
            using var writer = new StreamWriter(MediaStore.Open(name, FileMode.Append));
            writer.WriteLine($"{logEvent.Timestamp:O} [{logEvent.Level}] {logEvent.RenderMessage()}");
            if (logEvent.Exception != null)
            {
                writer.WriteLine(logEvent.Exception);
            }
        }
    }
}
