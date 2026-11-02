// Windows/src/Svaram.Core/Api/Dtos.cs
// Data transfer records and source-generated JSON serializer context for Svaram API v1

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Svaram.Core.Api;

public sealed record ConfigResponse(
    [property: JsonPropertyName("client_versions")] ClientVersionsDto? ClientVersions,
    [property: JsonPropertyName("output_modes")] IReadOnlyList<OutputModeDto>? OutputModes,
    [property: JsonPropertyName("pricing")] PricingConfigDto? Pricing
);

public sealed record ClientVersionsDto(
    [property: JsonPropertyName("windows_latest")] string? WindowsLatest,
    [property: JsonPropertyName("windows_minimum")] string? WindowsMinimum
);

public sealed record OutputModeDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("short_label")] string ShortLabel,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("icon_name")] string? IconName,
    [property: JsonPropertyName("is_default")] bool? IsDefault,
    [property: JsonPropertyName("presets")] IReadOnlyList<ModePresetDto>? Presets
);

public sealed record ModePresetDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("subtitle")] string? Subtitle,
    [property: JsonPropertyName("prompt_instruction")] string? PromptInstruction
);

public sealed record PricingConfigDto(
    [property: JsonPropertyName("cost_per_minute_inr")] double? CostPerMinuteInr,
    [property: JsonPropertyName("free_minutes_trial")] int? FreeMinutesTrial
);

public sealed record WalletResponse(
    [property: JsonPropertyName("trial_seconds")] int TrialSeconds,
    [property: JsonPropertyName("paid_seconds")] int PaidSeconds,
    [property: JsonPropertyName("total_seconds")] int TotalSeconds,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("trial_expires_at")] string? TrialExpiresAt,
    [property: JsonPropertyName("is_low_balance")] bool? IsLowBalance,
    [property: JsonPropertyName("display")] WalletDisplayDto? Display
);

public sealed record WalletDisplayDto(
    [property: JsonPropertyName("trial_minutes")] int? TrialMinutes,
    [property: JsonPropertyName("paid_minutes")] int? PaidMinutes,
    [property: JsonPropertyName("total_minutes")] int? TotalMinutes,
    [property: JsonPropertyName("paid_rupees")] double? PaidRupees
);

public sealed record DictationMeta(
    [property: JsonPropertyName("mode")] string Mode,
    [property: JsonPropertyName("platform")] string Platform,
    [property: JsonPropertyName("client_version")] string ClientVersion,
    [property: JsonPropertyName("estimated_seconds")] int EstimatedSeconds,
    [property: JsonPropertyName("app_context")] AppContextDto? AppContext,
    [property: JsonPropertyName("dictionary")] IReadOnlyList<string>? Dictionary = null,
    [property: JsonPropertyName("style_preset")] string? StylePreset = null,
    [property: JsonPropertyName("custom_prompt")] string? CustomPrompt = null
);

public sealed record AppContextDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("bundle_id")] string? BundleId = null,
    [property: JsonPropertyName("window_title")] string? WindowTitle = null,
    [property: JsonPropertyName("selected_text")] string? SelectedText = null,
    [property: JsonPropertyName("nearby_text")] string? NearbyText = null
);

public sealed record DictationResponse(
    [property: JsonPropertyName("dictation_id")] string DictationId,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("transcript")] string? Transcript,
    [property: JsonPropertyName("action_tag")] string? ActionTag,
    [property: JsonPropertyName("display_status")] string? DisplayStatus,
    [property: JsonPropertyName("billed_seconds")] int BilledSeconds,
    [property: JsonPropertyName("new_balance_seconds")] int NewBalanceSeconds,
    [property: JsonPropertyName("low_balance")] bool LowBalance
);

public sealed record ErrorEnvelope(
    [property: JsonPropertyName("error")] ErrorDetail Error
);

public sealed record ErrorDetail(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("retryable")] bool Retryable,
    [property: JsonPropertyName("request_id")] string? RequestId
);

public sealed record SupabaseTokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("token_type")] string? TokenType,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("refresh_token")] string RefreshToken
);

public sealed record UserResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("full_name")] string? FullName,
    [property: JsonPropertyName("status")] string? Status
);

[JsonSourceGenerationOptions(
    WriteIndented = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(ConfigResponse))]
[JsonSerializable(typeof(WalletResponse))]
[JsonSerializable(typeof(DictationMeta))]
[JsonSerializable(typeof(DictationResponse))]
[JsonSerializable(typeof(ErrorEnvelope))]
[JsonSerializable(typeof(SupabaseTokenResponse))]
[JsonSerializable(typeof(UserResponse))]
public sealed partial class SvaramJsonContext : JsonSerializerContext
{
}
