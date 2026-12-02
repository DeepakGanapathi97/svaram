using System.Text.Json.Serialization;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Represents the clipped target application context payload sent to the Svaram Cloud compose endpoint.</summary>
public sealed record ComposeAppContext
{
    /// <summary>Maximum character length permitted for appName and bundleId fields.</summary>
    // backend: prompts/compose.ts parseComposeRequest (clip 200)
    public const int MaxIdentifierLength = 200;

    /// <summary>Maximum character length permitted for the category field.</summary>
    // backend: prompts/compose.ts parseComposeRequest (clip 60)
    public const int MaxCategoryLength = 60;

    /// <summary>Maximum character length permitted for windowTitle and documentName fields.</summary>
    // backend: prompts/compose.ts parseComposeRequest (clip 500)
    public const int MaxMetadataLength = 500;

    /// <summary>Maximum character length permitted for selectedText and surroundingText fields.</summary>
    // backend: prompts/compose.ts LIMITS.text
    public const int MaxTextLength = 8_000;

    /// <summary>Initializes a compose application context snapshot.</summary>
    [JsonConstructor]
    public ComposeAppContext(
        string appName,
        string bundleId,
        string category,
        string windowTitle,
        string documentName,
        string selectedText,
        string surroundingText,
        bool isSecureField)
    {
        AppName = ComposeRequest.Clip(appName, MaxIdentifierLength);
        BundleId = ComposeRequest.Clip(bundleId, MaxIdentifierLength);
        Category = ComposeRequest.Clip(category, MaxCategoryLength);
        WindowTitle = ComposeRequest.Clip(windowTitle, MaxMetadataLength);
        DocumentName = ComposeRequest.Clip(documentName, MaxMetadataLength);
        SelectedText = isSecureField ? string.Empty : ComposeRequest.Clip(selectedText, MaxTextLength);
        SurroundingText = isSecureField ? string.Empty : ComposeRequest.Clip(surroundingText, MaxTextLength);
        IsSecureField = isSecureField;
    }

    /// <summary>Gets the clipped target application display name.</summary>
    [JsonPropertyName("appName")]
    public string AppName { get; init; }

    /// <summary>Gets the clipped executable name or bundle identifier.</summary>
    [JsonPropertyName("bundleId")]
    public string BundleId { get; init; }

    /// <summary>Gets the clipped application category string.</summary>
    [JsonPropertyName("category")]
    public string Category { get; init; }

    /// <summary>Gets the clipped target window title.</summary>
    [JsonPropertyName("windowTitle")]
    public string WindowTitle { get; init; }

    /// <summary>Gets the clipped active document name or path.</summary>
    [JsonPropertyName("documentName")]
    public string DocumentName { get; init; }

    /// <summary>Gets the clipped selected text at the cursor, or empty for secure fields.</summary>
    [JsonPropertyName("selectedText")]
    public string SelectedText { get; init; }

    /// <summary>Gets the clipped surrounding text near the cursor, or empty for secure fields.</summary>
    [JsonPropertyName("surroundingText")]
    public string SurroundingText { get; init; }

    /// <summary>Gets a value indicating whether the focused input is a secure password field.</summary>
    [JsonPropertyName("isSecureField")]
    public bool IsSecureField { get; init; }

    /// <summary>Builds a clipped <see cref="ComposeAppContext"/> from an <see cref="ActiveAppContext"/> snapshot.</summary>
    public static ComposeAppContext From(ActiveAppContext? appContext, bool includeCursorContext = true)
    {
        ActiveAppContext source = appContext ?? ActiveAppContext.Empty;
        ActiveAppContext effective = includeCursorContext ? source : source.WithoutCursorContext();
        return new ComposeAppContext(
            appName: effective.AppName,
            bundleId: effective.BundleId,
            category: effective.Category,
            windowTitle: effective.WindowTitle,
            documentName: effective.DocumentName,
            selectedText: effective.SelectedText,
            surroundingText: effective.SurroundingText,
            isSecureField: effective.IsSecureField);
    }
}
