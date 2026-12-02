namespace Svaram.Audio;

/// <summary>Describes the byte offsets and declared payload length of a located RIFF/WAVE subchunk.</summary>
public readonly record struct WavChunkInfo(int SizeOffset, int PayloadOffset, long PayloadSize);
