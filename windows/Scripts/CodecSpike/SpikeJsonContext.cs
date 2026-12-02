using System.Text.Json.Serialization;

namespace CodecSpike;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SpikeClipManifest))]
[JsonSerializable(typeof(SpikeReportDocument))]
internal sealed partial class SpikeJsonContext : JsonSerializerContext;
