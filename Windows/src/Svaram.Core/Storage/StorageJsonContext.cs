// Windows/src/Svaram.Core/Storage/StorageJsonContext.cs
// Source-generated System.Text.Json context for local storage.
// Clean Code Rule 1: No file over 400 lines.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Svaram.Core.Storage;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(UserSettings))]
[JsonSerializable(typeof(List<HistoryRecord>))]
[JsonSerializable(typeof(List<DailyUsageRecord>))]
public partial class StorageJsonContext : JsonSerializerContext
{
}
