namespace Svaram.Audio;

/// <summary>Plays short audio cues for dictation start, completion, and cancellation.</summary>
public interface ISoundCues
{
    /// <summary>Plays the cue indicating dictation recording has started.</summary>
    void Start();

    /// <summary>Plays the cue indicating dictation recording completed with speech.</summary>
    void Completion();

    /// <summary>Plays the cue indicating dictation recording was cancelled or aborted.</summary>
    void Abort();
}
