using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Svaram.Models;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Interactive Windows desktop tests verifying real Notepad, password box, and Edge UI Automation capture.</summary>
[Collection("InteractiveDesktop")]
public sealed class UiaContextReaderInteractiveTests
{
    /// <summary>Opens Notepad with known text, selects it, and verifies UiaContextReader reads identity, title, selection, and surrounding text.</summary>
    [Fact]
    [Trait("Category", "Interactive")]
    public async Task InteractiveNotepadReadsWindowTitleSelectionAndSurroundingText()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        CancellationToken ct = TestContext.Current.CancellationToken;
        string tempPath = Path.Combine(Path.GetTempPath(), $"svaram-p2-4-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(tempPath, "Hello Svaram Notepad context test.", ct);

        Process? notepad = null;
        try
        {
            notepad = Process.Start(new ProcessStartInfo("notepad.exe", $"\"{tempPath}\"")
            {
                UseShellExecute = true,
            });
            Assert.NotNull(notepad);

            using UiaContextReader reader = new();
            ActiveAppContext baseline = await WaitForForegroundBundleAsync(reader, "notepad.exe", TimeSpan.FromSeconds(10), ct);
            Assert.Equal("notepad.exe", baseline.BundleId);
            Assert.Equal("Notes / Docs", baseline.Category);

            // Select all text in the active Notepad window using WinForms SendKeys from an isolated child process.
            using Process? sendKeys = Process.Start(new ProcessStartInfo(
                "powershell.exe",
                "-NoProfile -NonInteractive -WindowStyle Hidden -Command \"Add-Type -AssemblyName System.Windows.Forms; Start-Sleep -Milliseconds 150; [System.Windows.Forms.SendKeys]::SendWait('^a')\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            if (sendKeys is not null)
            {
                await sendKeys.WaitForExitAsync(ct);
            }

            ActiveAppContext enriched = await reader.CaptureAsync(TimeSpan.FromSeconds(2), ct);
            Assert.Equal("notepad.exe", enriched.BundleId);
            Assert.False(enriched.IsSecureField);
            Assert.NotEmpty(enriched.WindowTitle);
            Assert.Contains("Hello Svaram Notepad", enriched.SelectedText, StringComparison.Ordinal);
            Assert.Contains("Hello Svaram Notepad", enriched.SurroundingText, StringComparison.Ordinal);
        }
        finally
        {
            TryKill(notepad);
            TryDeleteFile(tempPath);
        }
    }

    /// <summary>Opens a focused password box in a child WinForms process and verifies IsSecureField skips text.</summary>
    [Fact]
    [Trait("Category", "Interactive")]
    public async Task InteractivePasswordBoxSetsIsPasswordAndSkipsText()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        CancellationToken ct = TestContext.Current.CancellationToken;
        const string secret = "SuperSecretSvaramPassword987!";
        string script = """
            Add-Type -AssemblyName System.Windows.Forms
            $form = New-Object System.Windows.Forms.Form
            $form.Text = 'Svaram Password Gate'
            $form.TopMost = $true
            $box = New-Object System.Windows.Forms.TextBox
            $box.UseSystemPasswordChar = $true
            $box.Text = '__SECRET__'
            $box.Dock = 'Fill'
            $form.Controls.Add($box)
            $form.Add_Shown({ $form.Activate(); $box.Focus(); $box.SelectAll() })
            [void]$form.ShowDialog()
            """.Replace("__SECRET__", secret, StringComparison.Ordinal);

        string encodedScript = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        Process? host = null;
        try
        {
            host = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -STA -EncodedCommand {encodedScript}")
            {
                UseShellExecute = false,
                CreateNoWindow = false,
            });
            Assert.NotNull(host);

            using UiaContextReader reader = new();
            ActiveAppContext baseline = await WaitForForegroundTitleAsync(reader, "Svaram Password Gate", TimeSpan.FromSeconds(10), ct);
            Assert.Equal("Svaram Password Gate", baseline.WindowTitle);

            ActiveAppContext enriched = await reader.CaptureAsync(TimeSpan.FromSeconds(2), ct);
            Assert.True(enriched.IsSecureField);
            Assert.Equal(string.Empty, enriched.SelectedText);
            Assert.Equal(string.Empty, enriched.SurroundingText);
            Assert.DoesNotContain(secret, enriched.SelectedText, StringComparison.Ordinal);
            Assert.DoesNotContain(secret, enriched.SurroundingText, StringComparison.Ordinal);
        }
        finally
        {
            TryKill(host);
        }
    }

    /// <summary>Opens Microsoft Edge on a local loopback page and verifies window title capture and safe URL stripping.</summary>
    [Fact]
    [Trait("Category", "Interactive")]
    public async Task InteractiveEdgeReadsWindowTitleAndStripsUrlSecrets()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        CancellationToken ct = TestContext.Current.CancellationToken;
        int port = FindFreeLoopbackPort();
        using HttpListener listener = new();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();

        Task serverTask = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested && listener.IsListening)
            {
                try
                {
                    HttpListenerContext ctx = await listener.GetContextAsync().ConfigureAwait(false);
                    byte[] body = Encoding.UTF8.GetBytes("<!doctype html><html><head><title>Svaram Edge Parity Title</title></head><body><input type='text' autofocus value='hello edge'/></body></html>");
                    ctx.Response.ContentType = "text/html; charset=utf-8";
                    ctx.Response.ContentLength64 = body.Length;
                    await ctx.Response.OutputStream.WriteAsync(body, ct).ConfigureAwait(false);
                    ctx.Response.Close();
                }
                catch
                {
                    break;
                }
            }
        }, ct);

        string profileDir = Path.Combine(Path.GetTempPath(), $"svaram-edge-{Guid.NewGuid():N}");
        Directory.CreateDirectory(profileDir);
        Process? edge = null;
        try
        {
            string url = $"http://127.0.0.1:{port}/org/repo/pull/42?token=secret123#diff-1";
            edge = Process.Start(new ProcessStartInfo(
                "msedge.exe",
                $"--new-window --no-first-run --no-default-browser-check --user-data-dir=\"{profileDir}\" \"{url}\"")
            {
                UseShellExecute = true,
            });
            Assert.NotNull(edge);

            using UiaContextReader reader = new();
            ActiveAppContext edgeContext = await WaitForForegroundTitleAsync(reader, "Svaram Edge Parity Title", TimeSpan.FromSeconds(15), ct);
            Assert.Equal("msedge.exe", edgeContext.BundleId);
            Assert.True(edgeContext.IsBrowserApp);
            Assert.Contains("Svaram Edge Parity Title", edgeContext.WindowTitle, StringComparison.Ordinal);

            ActiveAppContext enriched = await reader.CaptureAsync(TimeSpan.FromSeconds(2), ct);
            Assert.Contains("Svaram Edge Parity Title", enriched.WindowTitle, StringComparison.Ordinal);
            Assert.DoesNotContain("secret123", enriched.DocumentName, StringComparison.Ordinal);
            Assert.DoesNotContain('#', enriched.DocumentName);
            Assert.DoesNotContain('?', enriched.DocumentName);
        }
        finally
        {
            TryKill(edge);
            listener.Stop();
            _ = serverTask;
            TryDeleteDirectory(profileDir);
        }
    }

    private static async Task<ActiveAppContext> WaitForForegroundBundleAsync(
        UiaContextReader reader,
        string expectedBundleId,
        TimeSpan timeout,
        CancellationToken ct)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            ActiveAppContext ctx = reader.CaptureBaseline();
            if (string.Equals(ctx.BundleId, expectedBundleId, StringComparison.OrdinalIgnoreCase))
            {
                return ctx;
            }

            await Task.Delay(50, ct);
        }

        return reader.CaptureBaseline();
    }

    private static async Task<ActiveAppContext> WaitForForegroundTitleAsync(
        UiaContextReader reader,
        string titleSubstring,
        TimeSpan timeout,
        CancellationToken ct)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            ActiveAppContext ctx = reader.CaptureBaseline();
            if (ctx.WindowTitle.Contains(titleSubstring, StringComparison.Ordinal))
            {
                return ctx;
            }

            await Task.Delay(50, ct);
        }

        return reader.CaptureBaseline();
    }

    private static int FindFreeLoopbackPort()
    {
        using TcpListener tcp = new(IPAddress.Loopback, 0);
        tcp.Start();
        return ((IPEndPoint)tcp.LocalEndpoint).Port;
    }

    private static void TryKill(Process? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(2000);
            }
        }
        catch
        {
        }
        finally
        {
            process.Dispose();
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
        }
    }
}
