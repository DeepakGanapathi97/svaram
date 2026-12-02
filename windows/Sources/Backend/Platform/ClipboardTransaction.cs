using System.ComponentModel;
using System.Text;
using Svaram.SystemServices;

namespace Svaram.Platform;

/// <summary>Provides an exclusive Win32 clipboard lock with busy retry, format snapshotting, privacy writes, and restore.</summary>
public sealed class ClipboardTransaction : IDisposable
{
    /// <summary>Win32 CF_DIB standard clipboard format identifier.</summary>
    public const uint CfDib = 8;

    /// <summary>Win32 CF_UNICODETEXT standard clipboard format identifier.</summary>
    public const uint CfUnicodeText = 13;

    /// <summary>Win32 CF_HDROP standard clipboard format identifier.</summary>
    public const uint CfHDrop = 15;

    /// <summary>Win32 CF_DIBV5 standard clipboard format identifier.</summary>
    public const uint CfDibV5 = 17;

    /// <summary>Registered clipboard format name for HTML fragments.</summary>
    public const string HtmlFormatName = "HTML Format";

    /// <summary>Registered clipboard format name for RTF content.</summary>
    public const string RichTextFormatName = "Rich Text Format";

    /// <summary>Registered clipboard format name for PNG images.</summary>
    public const string PngFormatName = "PNG";

    /// <summary>Registered clipboard format suppressing clipboard monitor processing.</summary>
    public const string ExcludeFromMonitorProcessingFormatName = "ExcludeClipboardContentFromMonitorProcessing";

    /// <summary>Registered clipboard format controlling Windows Clipboard History inclusion.</summary>
    public const string CanIncludeInClipboardHistoryFormatName = "CanIncludeInClipboardHistory";

    /// <summary>Registered clipboard format controlling Windows Cloud Clipboard upload.</summary>
    public const string CanUploadToCloudClipboardFormatName = "CanUploadToCloudClipboard";

    /// <summary>Maximum number of OpenClipboard attempts when the clipboard is held by another window.</summary>
    // macOS: AccessibilityBridge.pasteText (16 retry cadence)
    public const int MaxOpenAttempts = 16;

    /// <summary>Delay between OpenClipboard attempts when the clipboard is busy.</summary>
    // macOS: AccessibilityBridge.pasteText (15_000_000 ns)
    public static readonly TimeSpan OpenRetryDelay = TimeSpan.FromMilliseconds(15);

    /// <summary>Maximum payload byte count copied for a single clipboard format entry.</summary>
    public const int MaxFormatPayloadBytes = 64 * 1024 * 1024;

    private static readonly byte[] DwordOne = [1, 0, 0, 0];
    private static readonly byte[] DwordZero = [0, 0, 0, 0];

    private readonly IClipboardInterop _interop;
    private readonly nint _ownerHwnd;
    private bool _disposed;

    private ClipboardTransaction(IClipboardInterop interop, nint ownerHwnd)
    {
        _interop = interop;
        _ownerHwnd = ownerHwnd;
    }

    /// <summary>Opens the Win32 clipboard synchronously on the calling thread in a single attempt, throwing if busy.</summary>
    public static ClipboardTransaction Open(bool forWrite = false)
    {
        Win32ClipboardInterop interop = new();
        return TryOpenCore(interop, forWrite, out int lastError)
            ?? throw new Win32Exception(lastError, "Failed to open clipboard.");
    }

    /// <summary>Attempts to open the Win32 clipboard synchronously on the calling thread in a single attempt.</summary>
    public static ClipboardTransaction? TryOpen(bool forWrite = false) =>
        TryOpenCore(new Win32ClipboardInterop(), forWrite, out _);

    /// <summary>Opens the Win32 clipboard with retry, executes <paramref name="action"/> synchronously while open, and closes on the same thread.</summary>
    public static Task<T> ExecuteAsync<T>(
        bool forWrite,
        Func<ClipboardTransaction, T> action,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(new Win32ClipboardInterop(), forWrite, action, timeProvider, cancellationToken);

    internal static async Task<T> ExecuteAsync<T>(
        IClipboardInterop interop,
        bool forWrite,
        Func<ClipboardTransaction, T> action,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(interop);
        ArgumentNullException.ThrowIfNull(action);
        cancellationToken.ThrowIfCancellationRequested();

        TimeProvider clock = timeProvider ?? TimeProvider.System;
        int lastError = 0;

        for (int attempt = 0; attempt < MaxOpenAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ClipboardTransaction? tx = TryOpenCore(interop, forWrite, out lastError);
            if (tx is not null)
            {
                using (tx)
                {
                    return action(tx);
                }
            }

            if (attempt + 1 < MaxOpenAttempts)
            {
                await Task.Delay(OpenRetryDelay, clock, cancellationToken).ConfigureAwait(false);
            }
        }

        throw new Win32Exception(lastError, "Failed to open clipboard because it remained busy.");
    }

    /// <summary>Captures a multi-format snapshot of restorable formats currently on the clipboard, or null if empty.</summary>
    public ClipboardSnapshot? CaptureSnapshot()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        uint htmlFormatId = _interop.RegisterClipboardFormat(HtmlFormatName);
        uint rtfFormatId = _interop.RegisterClipboardFormat(RichTextFormatName);
        uint pngFormatId = _interop.RegisterClipboardFormat(PngFormatName);

        IReadOnlyList<uint> availableFormats = _interop.EnumerateFormats();
        List<ClipboardFormatData> entries = [];

        foreach (uint formatId in availableFormats)
        {
            string? formatName = ResolveRestorableFormatName(formatId, htmlFormatId, rtfFormatId, pngFormatId);
            if (formatName is null)
            {
                continue;
            }

            byte[]? payload = _interop.ReadFormatData(formatId, MaxFormatPayloadBytes);
            if (payload is null || payload.Length == 0)
            {
                continue;
            }

            entries.Add(new ClipboardFormatData(formatId, formatName, payload));
        }

        return entries.Count == 0 ? null : new ClipboardSnapshot(entries);
    }

    /// <summary>Clears the clipboard, writes Unicode text with optional history/cloud exclusions, and returns the sequence number.</summary>
    public uint WriteText(string text, bool excludeFromHistory = true)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(text);

        if (!_interop.EmptyClipboard())
        {
            throw new Win32Exception("Failed to empty clipboard before writing text.");
        }

        byte[] unicodeBytes = Encoding.Unicode.GetBytes(text + "\0");
        if (!_interop.WriteFormatData(CfUnicodeText, unicodeBytes))
        {
            throw new Win32Exception("Failed to write CF_UNICODETEXT to clipboard.");
        }

        if (excludeFromHistory)
        {
            WriteRegisteredDword(ExcludeFromMonitorProcessingFormatName, DwordOne);
            WriteRegisteredDword(CanIncludeInClipboardHistoryFormatName, DwordZero);
            WriteRegisteredDword(CanUploadToCloudClipboardFormatName, DwordZero);
        }

        return _interop.GetClipboardSequenceNumber();
    }

    /// <summary>Clears the clipboard and restores each format payload recorded in <paramref name="snapshot"/>.</summary>
    public bool RestoreSnapshot(ClipboardSnapshot snapshot)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(snapshot);

        if (snapshot.IsEmpty)
        {
            return false;
        }

        if (!_interop.EmptyClipboard())
        {
            return false;
        }

        int restoredCount = 0;
        foreach (ClipboardFormatData entry in snapshot.Entries)
        {
            uint targetFormatId = ResolveWriteFormatId(entry);
            if (targetFormatId == 0)
            {
                continue;
            }

            if (_interop.WriteFormatData(targetFormatId, entry.Data.Span))
            {
                restoredCount++;
            }
        }

        return restoredCount > 0;
    }

    /// <summary>Closes the Win32 clipboard lock and destroys any temporary owner window.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _interop.CloseClipboard();
        }
        finally
        {
            if (_ownerHwnd != 0)
            {
                _interop.DestroyWindow(_ownerHwnd);
            }
        }
    }

    private static ClipboardTransaction? TryOpenCore(IClipboardInterop interop, bool forWrite, out int lastError)
    {
        nint ownerHwnd = forWrite ? interop.CreateMessageOnlyOwnerWindow() : 0;
        if (interop.OpenClipboard(ownerHwnd, out lastError))
        {
            return new ClipboardTransaction(interop, ownerHwnd);
        }

        if (ownerHwnd != 0)
        {
            interop.DestroyWindow(ownerHwnd);
        }

        return null;
    }

    private static string? ResolveRestorableFormatName(
        uint formatId,
        uint htmlFormatId,
        uint rtfFormatId,
        uint pngFormatId)
    {
        if (formatId == CfUnicodeText)
        {
            return "CF_UNICODETEXT";
        }

        if (formatId == CfHDrop)
        {
            return "CF_HDROP";
        }

        if (formatId == CfDib)
        {
            return "CF_DIB";
        }

        if (formatId == CfDibV5)
        {
            return "CF_DIBV5";
        }

        if (htmlFormatId != 0 && formatId == htmlFormatId)
        {
            return HtmlFormatName;
        }

        if (rtfFormatId != 0 && formatId == rtfFormatId)
        {
            return RichTextFormatName;
        }

        if (pngFormatId != 0 && formatId == pngFormatId)
        {
            return PngFormatName;
        }

        return null;
    }

    private uint ResolveWriteFormatId(ClipboardFormatData entry) => entry.FormatName switch
    {
        "CF_UNICODETEXT" => CfUnicodeText,
        "CF_HDROP" => CfHDrop,
        "CF_DIB" => CfDib,
        "CF_DIBV5" => CfDibV5,
        { Length: > 0 } name => _interop.RegisterClipboardFormat(name) is uint registered and not 0
            ? registered
            : entry.FormatId,
        _ => entry.FormatId,
    };

    private void WriteRegisteredDword(string formatName, ReadOnlySpan<byte> dwordBytes)
    {
        uint formatId = _interop.RegisterClipboardFormat(formatName);
        if (formatId != 0)
        {
            _ = _interop.WriteFormatData(formatId, dwordBytes);
        }
    }
}
