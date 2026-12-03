using Svaram.Audio;
using Svaram.Models;

namespace Svaram.State;

/// <summary>Holds a recorded dictation payload and settings in memory only so a failed run can be retried.</summary>
// macOS: PendingDictation
internal sealed record PendingDictation(
    AudioCaptureResult Capture,
    OutputMode Mode,
    TranscriptionSource TranscriptionSource,
    FormatterSource FormatterSource,
    string LocalAsrModelId,
    string ActiveModelLabel,
    string ModelId,
    string ApiKey,
    string CustomInstruction,
    IReadOnlyList<string> DictionaryTerms,
    ActiveAppContext Context,
    DictationTarget Target);
