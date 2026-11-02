package com.deepakganapathi.svaram.ui.theme

import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.graphics.Color

@Immutable
data class SvaramPalette(
    val windowBg: Color,
    val canvasBg: Color,
    val cardBg: Color,
    val cardBorder: Color,
    val textPrimary: Color,
    val textSecondary: Color,
    val activePill: Color,
    val activePillText: Color,
    val inactiveNavText: Color,
    val badgeBg: Color,
    val badgeStroke: Color,
    val accentPrimary: Color,
    val blueRing: Color,
    val isDark: Boolean
)

val LightSvaramPalette = SvaramPalette(
    windowBg = SvaramTokens.Colors.BgSurfaceLight,
    canvasBg = SvaramTokens.Colors.BgCanvasLight,
    cardBg = SvaramTokens.Colors.BgSurfaceLight,
    cardBorder = SvaramTokens.Colors.BorderSubtleLight,
    textPrimary = SvaramTokens.Colors.TextPrimaryLight,
    textSecondary = SvaramTokens.Colors.TextSecondaryLight,
    activePill = SvaramTokens.Colors.BgSurfaceRaisedLight,
    activePillText = SvaramTokens.Colors.AccentTextLight,
    inactiveNavText = SvaramTokens.Colors.TextMutedLight,
    badgeBg = SvaramTokens.Colors.BgSurfaceRaisedLight,
    badgeStroke = SvaramTokens.Colors.BorderSubtleLight,
    accentPrimary = SvaramTokens.Colors.AccentFillLight,
    blueRing = SvaramTokens.Colors.BorderStrongLight,
    isDark = false
)

val DarkSvaramPalette = SvaramPalette(
    windowBg = SvaramTokens.Colors.BgSurfaceDark,
    canvasBg = SvaramTokens.Colors.BgCanvasDark,
    cardBg = SvaramTokens.Colors.BgSurfaceDark,
    cardBorder = SvaramTokens.Colors.BorderSubtleDark,
    textPrimary = SvaramTokens.Colors.TextPrimaryDark,
    textSecondary = SvaramTokens.Colors.TextSecondaryDark,
    activePill = SvaramTokens.Colors.BgSurfaceRaisedDark,
    activePillText = SvaramTokens.Colors.AccentTextDark,
    inactiveNavText = SvaramTokens.Colors.TextMutedDark,
    badgeBg = SvaramTokens.Colors.BgSurfaceRaisedDark,
    badgeStroke = SvaramTokens.Colors.BorderSubtleDark,
    accentPrimary = SvaramTokens.Colors.AccentFillDark,
    blueRing = SvaramTokens.Colors.BorderStrongDark,
    isDark = true
)

val LocalSvaramColors = staticCompositionLocalOf { LightSvaramPalette }

object SvaramTheme {
    val colors: SvaramPalette
        @Composable
        @ReadOnlyComposable
        get() = LocalSvaramColors.current
}

@Composable
fun SvaramTheme(
    darkTheme: Boolean = false,
    content: @Composable () -> Unit
) {
    val palette = if (darkTheme) DarkSvaramPalette else LightSvaramPalette

    val materialColors = if (darkTheme) {
        darkColorScheme(
            primary = palette.accentPrimary,
            background = palette.canvasBg,
            surface = palette.cardBg,
            onBackground = palette.textPrimary,
            onSurface = palette.textPrimary
        )
    } else {
        lightColorScheme(
            primary = palette.accentPrimary,
            background = palette.canvasBg,
            surface = palette.cardBg,
            onBackground = palette.textPrimary,
            onSurface = palette.textPrimary
        )
    }

    CompositionLocalProvider(LocalSvaramColors provides palette) {
        MaterialTheme(
            colorScheme = materialColors,
            typography = Typography,
            content = content
        )
    }
}
