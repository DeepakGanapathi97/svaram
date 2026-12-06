using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Accessibility;

namespace Svaram.Platform;

/// <summary>Single-instance UI Automation COM backend running exclusively on the dedicated STA thread.</summary>
internal sealed class Win32UiAutomationBackend(TimeProvider timeProvider) : IUiAutomationBackend
{
    private const uint ConnectionTimeoutMs = 150;
    private const uint TransactionTimeoutMs = 200;
    private const int MaxSelectionReadLength = 8192;
    private const int SurroundingWindowRadiusChars = 1250;
    private const int SurroundingRangeReadCap = 2048;
    private const int MaxDocumentFallbackReadLength = 8192;
    private const int MaxBrowserTreeDepth = 10;
    private const int MaxBrowserNodesVisited = 140;

    private static readonly TimeSpan MinRemainingBudgetForBrowserProbe = TimeSpan.FromMilliseconds(35);

    private static readonly string[] BrowserAddressBarAutomationIds =
    [
        "urlbar-input",
        "OmniboxViewViews",
        "addressbar",
        "view_1022",
    ];

    private static readonly string[] BrowserAddressBarExactNames =
    [
        "Address and search bar",
        "Search or enter address",
    ];

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private IUIAutomation? _automation;

    /// <inheritdoc />
    public void Initialize()
    {
        if (_automation is not null)
        {
            return;
        }

        IUIAutomation? instance = TryCreateAutomation(typeof(CUIAutomation8).GUID)
            ?? TryCreateAutomation(typeof(CUIAutomation).GUID);

        if (instance is IUIAutomation2 automation2)
        {
            try
            {
                automation2.ConnectionTimeout = ConnectionTimeoutMs;
                automation2.TransactionTimeout = TransactionTimeoutMs;
            }
            catch (COMException)
            {
            }
        }

        _automation = instance;
    }

    /// <inheritdoc />
    public UiaEnrichedContext CaptureFocusedContext(UiaCaptureRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_automation is null)
        {
            return new UiaEnrichedContext(0, false, null, null, null, null);
        }

        long startTimestamp = _timeProvider.GetTimestamp();
        using ComRcwScope<IUIAutomationElement> focusedScope = new(TryGetFocusedElement(_automation));
        IUIAutomationElement? focused = focusedScope.Value;

        if (focused is null)
        {
            string? fallbackAddress = TryExtractBrowserAddressIfCheap(
                _automation,
                request,
                focused: null,
                startTimestamp,
                cancellationToken);
            return new UiaEnrichedContext(0, false, null, null, null, null, fallbackAddress);
        }

        int focusedPid = TryGetProcessId(focused);
        if (focusedPid == request.OwnProcessId && request.OwnProcessId > 0)
        {
            return new UiaEnrichedContext(focusedPid, false, null, null, null, null);
        }

        bool isPassword = TryGetIsPassword(focused);
        if (isPassword)
        {
            string? securePageAddress = TryExtractBrowserAddressIfCheap(
                _automation,
                request,
                focused,
                startTimestamp,
                cancellationToken);
            return new UiaEnrichedContext(
                FocusedProcessId: focusedPid,
                IsPassword: true,
                RawSelectedText: null,
                RawSurroundingText: null,
                SelectedLocationUtf16: null,
                SelectedLengthUtf16: null,
                RawBrowserAddress: securePageAddress);
        }

        string? rawSelected = null;
        string? rawSurrounding = null;
        int? selectedLoc = null;
        int? selectedLen = null;

        bool gotText = TryExtractTextPattern(
            focused,
            out rawSelected,
            out rawSurrounding,
            out selectedLoc,
            out selectedLen,
            cancellationToken);

        if (!gotText)
        {
            TryExtractValuePatternText(focused, out rawSurrounding);
        }

        string? browserAddress = TryExtractBrowserAddressIfCheap(
            _automation,
            request,
            focused,
            startTimestamp,
            cancellationToken);

        return new UiaEnrichedContext(
            FocusedProcessId: focusedPid,
            IsPassword: false,
            RawSelectedText: rawSelected,
            RawSurroundingText: rawSurrounding,
            SelectedLocationUtf16: selectedLoc,
            SelectedLengthUtf16: selectedLen,
            RawBrowserAddress: browserAddress);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        IUIAutomation? toRelease = _automation;
        _automation = null;
        ReleaseComObject(toRelease);
    }

    private static IUIAutomation? TryCreateAutomation(Guid clsid)
    {
        try
        {
            HRESULT hr = PInvoke.CoCreateInstance(in clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, out IUIAutomation instance);
            if (hr.Succeeded && instance is not null)
            {
                return instance;
            }
        }
        catch (COMException)
        {
        }
        catch (InvalidCastException)
        {
        }

        return null;
    }

    private static IUIAutomationElement? TryGetFocusedElement(IUIAutomation automation)
    {
        try
        {
            return automation.GetFocusedElement();
        }
        catch (COMException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static int TryGetProcessId(IUIAutomationElement element)
    {
        try
        {
            return element.CurrentProcessId;
        }
        catch (COMException)
        {
            return 0;
        }
    }

    private static bool TryGetIsPassword(IUIAutomationElement element)
    {
        try
        {
            return element.CurrentIsPassword;
        }
        catch (COMException)
        {
            return false;
        }
    }

    private static UIA_CONTROLTYPE_ID TryGetControlType(IUIAutomationElement element)
    {
        try
        {
            return element.CurrentControlType;
        }
        catch (COMException)
        {
            return 0;
        }
    }

    private static string TryGetAutomationId(IUIAutomationElement element)
    {
        try
        {
            return ConsumeBstr(element.CurrentAutomationId);
        }
        catch (COMException)
        {
            return string.Empty;
        }
    }

    private static string TryGetClassName(IUIAutomationElement element)
    {
        try
        {
            return ConsumeBstr(element.CurrentClassName);
        }
        catch (COMException)
        {
            return string.Empty;
        }
    }

    private static string TryGetName(IUIAutomationElement element)
    {
        try
        {
            return ConsumeBstr(element.CurrentName);
        }
        catch (COMException)
        {
            return string.Empty;
        }
    }

    private static bool TryExtractTextPattern(
        IUIAutomationElement element,
        out string? rawSelected,
        out string? rawSurrounding,
        out int? selectedLoc,
        out int? selectedLen,
        CancellationToken cancellationToken)
    {
        rawSelected = null;
        rawSurrounding = null;
        selectedLoc = null;
        selectedLen = null;

        IUIAutomationTextPattern? textPattern = TryGetCurrentPattern<IUIAutomationTextPattern>(
            element,
            UIA_PATTERN_ID.UIA_TextPatternId);

        if (textPattern is null)
        {
            return false;
        }

        using ComRcwScope<IUIAutomationTextPattern> patternScope = new(textPattern);
        try
        {
            using ComRcwScope<IUIAutomationTextRangeArray> selectionScope = new(TryGetSelection(textPattern));
            IUIAutomationTextRangeArray? selectionArray = selectionScope.Value;

            if (selectionArray is { Length: > 0 })
            {
                using ComRcwScope<IUIAutomationTextRange> selRangeScope = new(selectionArray.GetElement(0));
                if (selRangeScope.Value is not null)
                {
                    rawSelected = ConsumeBstr(selRangeScope.Value.GetText(MaxSelectionReadLength));
                    cancellationToken.ThrowIfCancellationRequested();

                    if (TryExtractCaretWindow(
                        selRangeScope.Value,
                        rawSelected,
                        out rawSurrounding,
                        out selectedLoc,
                        out selectedLen,
                        cancellationToken))
                    {
                        return true;
                    }
                }
            }

            rawSurrounding = TryReadDocumentTail(textPattern);
            return rawSelected is not null || rawSurrounding is not null;
        }
        catch (COMException)
        {
            return rawSelected is not null || rawSurrounding is not null;
        }
    }

    private static IUIAutomationTextRangeArray? TryGetSelection(IUIAutomationTextPattern textPattern)
    {
        try
        {
            return textPattern.GetSelection();
        }
        catch (COMException)
        {
            return null;
        }
    }

    private static bool TryExtractCaretWindow(
        IUIAutomationTextRange selectionRange,
        string rawSelected,
        out string rawSurrounding,
        out int? selectedLoc,
        out int? selectedLen,
        CancellationToken cancellationToken)
    {
        rawSurrounding = string.Empty;
        selectedLoc = null;
        selectedLen = null;

        try
        {
            using ComRcwScope<IUIAutomationTextRange> beforeScope = new(selectionRange.Clone());
            if (beforeScope.Value is null)
            {
                return false;
            }

            beforeScope.Value.MoveEndpointByRange(
                TextPatternRangeEndpoint.TextPatternRangeEndpoint_End,
                selectionRange,
                TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start);
            _ = beforeScope.Value.MoveEndpointByUnit(
                TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start,
                TextUnit.TextUnit_Character,
                -SurroundingWindowRadiusChars);

            string beforeText = ConsumeBstr(beforeScope.Value.GetText(SurroundingRangeReadCap));
            cancellationToken.ThrowIfCancellationRequested();

            string selSnippet = SliceWithoutSplittingSurrogate(rawSelected, SurroundingWindowRadiusChars);

            using ComRcwScope<IUIAutomationTextRange> afterScope = new(selectionRange.Clone());
            if (afterScope.Value is null)
            {
                return false;
            }

            afterScope.Value.MoveEndpointByRange(
                TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start,
                selectionRange,
                TextPatternRangeEndpoint.TextPatternRangeEndpoint_End);
            _ = afterScope.Value.MoveEndpointByUnit(
                TextPatternRangeEndpoint.TextPatternRangeEndpoint_End,
                TextUnit.TextUnit_Character,
                SurroundingWindowRadiusChars);

            string afterText = ConsumeBstr(afterScope.Value.GetText(SurroundingRangeReadCap));

            rawSurrounding = string.Concat(beforeText, selSnippet, afterText);
            if (rawSurrounding.Length == 0)
            {
                return false;
            }

            selectedLoc = beforeText.Length;
            selectedLen = selSnippet.Length;
            return true;
        }
        catch (COMException)
        {
            return false;
        }
    }

    private static string? TryReadDocumentTail(IUIAutomationTextPattern textPattern)
    {
        try
        {
            using ComRcwScope<IUIAutomationTextRange> docScope = new(textPattern.DocumentRange);
            IUIAutomationTextRange? docRange = docScope.Value;
            if (docRange is null)
            {
                return null;
            }

            try
            {
                using ComRcwScope<IUIAutomationTextRange> tailScope = new(docRange.Clone());
                if (tailScope.Value is not null)
                {
                    tailScope.Value.MoveEndpointByRange(
                        TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start,
                        docRange,
                        TextPatternRangeEndpoint.TextPatternRangeEndpoint_End);
                    _ = tailScope.Value.MoveEndpointByUnit(
                        TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start,
                        TextUnit.TextUnit_Character,
                        -SurroundingWindowRadiusChars);
                    return ConsumeBstr(tailScope.Value.GetText(SurroundingRangeReadCap));
                }
            }
            catch (COMException)
            {
            }

            return ConsumeBstr(docRange.GetText(MaxDocumentFallbackReadLength));
        }
        catch (COMException)
        {
            return null;
        }
    }

    private static void TryExtractValuePatternText(IUIAutomationElement element, out string? rawValue)
    {
        rawValue = null;
        UIA_CONTROLTYPE_ID controlType = TryGetControlType(element);
        if (controlType != UIA_CONTROLTYPE_ID.UIA_EditControlTypeId
            && controlType != UIA_CONTROLTYPE_ID.UIA_DocumentControlTypeId)
        {
            return;
        }

        rawValue = TryReadValuePatternString(element);
    }

    private static string? TryReadValuePatternString(IUIAutomationElement element)
    {
        try
        {
            IUIAutomationValuePattern? valuePattern = TryGetCurrentPattern<IUIAutomationValuePattern>(
                element,
                UIA_PATTERN_ID.UIA_ValuePatternId);
            if (valuePattern is null)
            {
                return null;
            }

            using ComRcwScope<IUIAutomationValuePattern> scope = new(valuePattern);
            return ConsumeBstr(valuePattern.CurrentValue);
        }
        catch (COMException)
        {
            return null;
        }
    }

    private static unsafe T? TryGetCurrentPattern<T>(IUIAutomationElement element, UIA_PATTERN_ID patternId)
        where T : class
    {
        try
        {
            Guid iid = typeof(T).GUID;
            element.GetCurrentPatternAs(patternId, &iid, out void* pPattern);
            return pPattern is null
                ? null
                : ComAudioHelpers.WrapComPointer<T>(pPattern, $"UI Automation pattern {typeof(T).Name} is unavailable.");
        }
        catch (COMException)
        {
            return null;
        }
        catch (InvalidCastException)
        {
            return null;
        }
    }

    private string? TryExtractBrowserAddressIfCheap(
        IUIAutomation automation,
        UiaCaptureRequest request,
        IUIAutomationElement? focused,
        long startTimestamp,
        CancellationToken cancellationToken)
    {
        if (!request.ShouldProbeBrowserAddressBar || request.WindowHandle == IntPtr.Zero)
        {
            return null;
        }

        TimeSpan elapsed = _timeProvider.GetElapsedTime(startTimestamp);
        TimeSpan remaining = request.TotalBudget - elapsed;
        if (remaining < MinRemainingBudgetForBrowserProbe || cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        if (focused is not null && IsBrowserAddressBarEdit(focused))
        {
            return TryGetIsPassword(focused) ? null : TryReadValuePatternString(focused);
        }

        TimeSpan probeBudget = remaining < request.AddressBarLookupBudget
            ? remaining
            : request.AddressBarLookupBudget;
        long probeStartTimestamp = _timeProvider.GetTimestamp();

        IUIAutomationElement? windowRoot;
        try
        {
            windowRoot = automation.ElementFromHandle(new HWND(request.WindowHandle));
        }
        catch (COMException)
        {
            return null;
        }

        if (windowRoot is null)
        {
            return null;
        }

        IUIAutomationTreeWalker? walker;
        try
        {
            walker = automation.ControlViewWalker;
        }
        catch (COMException)
        {
            ReleaseComObject(windowRoot);
            return null;
        }

        if (walker is null)
        {
            ReleaseComObject(windowRoot);
            return null;
        }

        using ComRcwScope<IUIAutomationTreeWalker> walkerScope = new(walker);
        Queue<(IUIAutomationElement Element, int Depth)> queue = new();
        queue.Enqueue((windowRoot, 0));

        try
        {
            int visited = 0;
            while (queue.Count > 0 && visited < MaxBrowserNodesVisited)
            {
                if (cancellationToken.IsCancellationRequested || _timeProvider.GetElapsedTime(probeStartTimestamp) >= probeBudget)
                {
                    break;
                }

                (IUIAutomationElement current, int depth) = queue.Dequeue();
                using ComRcwScope<IUIAutomationElement> currentScope = new(current);
                visited++;

                UIA_CONTROLTYPE_ID controlType = TryGetControlType(current);
                if (controlType == UIA_CONTROLTYPE_ID.UIA_EditControlTypeId && IsBrowserAddressBarEdit(current, controlType))
                {
                    return TryGetIsPassword(current) ? null : TryReadValuePatternString(current);
                }

                if (depth >= MaxBrowserTreeDepth || ShouldPruneBrowserSubtree(controlType))
                {
                    continue;
                }

                EnqueueChildren(walker, current, depth + 1, queue);
            }
        }
        catch (COMException)
        {
        }
        finally
        {
            while (queue.Count > 0)
            {
                (IUIAutomationElement leftover, _) = queue.Dequeue();
                ReleaseComObject(leftover);
            }
        }

        return null;
    }

    private static void EnqueueChildren(
        IUIAutomationTreeWalker walker,
        IUIAutomationElement parent,
        int childDepth,
        Queue<(IUIAutomationElement Element, int Depth)> queue)
    {
        IUIAutomationElement? child = walker.GetFirstChildElement(parent);
        while (child is not null)
        {
            queue.Enqueue((child, childDepth));
            child = walker.GetNextSiblingElement(child);
        }
    }

    private static bool ShouldPruneBrowserSubtree(UIA_CONTROLTYPE_ID controlType) =>
        controlType == UIA_CONTROLTYPE_ID.UIA_DocumentControlTypeId
        || controlType == UIA_CONTROLTYPE_ID.UIA_ListControlTypeId
        || controlType == UIA_CONTROLTYPE_ID.UIA_TreeControlTypeId
        || controlType == UIA_CONTROLTYPE_ID.UIA_TableControlTypeId
        || controlType == UIA_CONTROLTYPE_ID.UIA_DataGridControlTypeId;

    private static bool IsBrowserAddressBarEdit(IUIAutomationElement element) =>
        IsBrowserAddressBarEdit(element, TryGetControlType(element));

    private static bool IsBrowserAddressBarEdit(IUIAutomationElement element, UIA_CONTROLTYPE_ID controlType)
    {
        if (controlType != UIA_CONTROLTYPE_ID.UIA_EditControlTypeId)
        {
            return false;
        }

        string automationId = TryGetAutomationId(element);
        if (automationId.Length > 0)
        {
            foreach (string knownId in BrowserAddressBarAutomationIds)
            {
                if (string.Equals(automationId, knownId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        string className = TryGetClassName(element);
        if (string.Equals(className, "OmniboxViewViews", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string name = TryGetName(element);
        if (name.Length == 0)
        {
            return false;
        }

        foreach (string knownName in BrowserAddressBarExactNames)
        {
            if (string.Equals(name, knownName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return name.Contains("address and search bar", StringComparison.OrdinalIgnoreCase)
            || (name.StartsWith("Search with ", StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(" or enter address", StringComparison.OrdinalIgnoreCase));
    }

    private static string SliceWithoutSplittingSurrogate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        int cut = maxLength;
        if (cut > 0 && char.IsHighSurrogate(value[cut - 1]))
        {
            cut--;
        }

        return value[..cut];
    }

    private static unsafe string ConsumeBstr(BSTR bstr)
    {
        if (bstr.Value is null)
        {
            return string.Empty;
        }

        try
        {
            return bstr.AsSpan().ToString();
        }
        finally
        {
            PInvoke.SysFreeString(bstr);
        }
    }

    private static void ReleaseComObject(object? obj)
    {
        if (obj is not null && Marshal.IsComObject(obj))
        {
            _ = Marshal.ReleaseComObject(obj);
        }
    }

    private ref struct ComRcwScope<T>(T? value) : IDisposable
        where T : class
    {
        private T? _value = value;

        public T? Value => _value;

        public void Dispose()
        {
            T? toRelease = _value;
            _value = null;
            ReleaseComObject(toRelease);
        }
    }
}
