// Windows/src/Svaram.Platform/App/SingleInstance.cs
// Named Mutex and Named Pipe IPC for single-instance enforcement and protocol activation forwarding

using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Svaram.Platform.App;

public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Global\Svaram_App_SingleInstance_Mutex";
    private const string PipeName = "Svaram_App_SingleInstance_Pipe";

    private Mutex? _mutex;
    private CancellationTokenSource? _cts;
    private Task? _listenerTask;

    public bool IsFirstInstance { get; private set; }

    public event Action<string[]>? ArgumentsReceived;

    public bool TryAcquire(string[] startupArgs)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            IsFirstInstance = true;
            return true;
        }

        try
        {
            _mutex = new Mutex(true, MutexName, out bool createdNew);
            if (createdNew)
            {
                IsFirstInstance = true;
                StartNamedPipeServer();
                return true;
            }
            else
            {
                IsFirstInstance = false;
                ForwardArgsToFirstInstance(startupArgs);
                return false;
            }
        }
        catch (AbandonedMutexException)
        {
            IsFirstInstance = true;
            StartNamedPipeServer();
            return true;
        }
        catch
        {
            IsFirstInstance = true;
            return true;
        }
    }

    private void StartNamedPipeServer()
    {
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        _listenerTask = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(ct);

                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var line = await reader.ReadLineAsync(ct);
                    if (!string.IsNullOrEmpty(line))
                    {
                        var args = line.Split('\t', StringSplitOptions.RemoveEmptyEntries);
                        ArgumentsReceived?.Invoke(args);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    // Brief backoff before next pipe connection attempt
                    await Task.Delay(200, ct);
                }
            }
        }, ct);
    }

    private static void ForwardArgsToFirstInstance(string[] args)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(2000); // 2 second timeout

            using var writer = new StreamWriter(client, Encoding.UTF8) { AutoFlush = true };
            var message = string.Join('\t', args);
            writer.WriteLine(message);
        }
        catch
        {
            // Silently terminate secondary instance if communication fails
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();

        if (_mutex != null)
        {
            if (IsFirstInstance)
            {
                try { _mutex.ReleaseMutex(); } catch { }
            }
            _mutex.Dispose();
            _mutex = null;
        }
    }
}
