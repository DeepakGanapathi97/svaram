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
    windowBg = SvaramLightWhite,
    canvasBg = SvaramLightCanvasBg,
    cardBg = SvaramLightCardBg,
    cardBorder = SvaramLightCardBorder,
    textPrimary = SvaramLightTextPrimary,
    textSecondary = SvaramLightTextSecondary,
    activePill = SvaramLightSidebarActivePill,
    activePillText = SvaramLightSidebarActiveText,
    inactiveNavText = SvaramLightSidebarInactiveText,
    badgeBg = SvaramLightBadgeCardBg,
    badgeStroke = SvaramLightBadgeCardStroke,
    accentPrimary = SvaramLightAccentBlue,
    blueRing = SvaramLightBlueRing,
    isDark = false
)

val DarkSvaramPalette = SvaramPalette(
    windowBg = DarkWindowBackground,
    canvasBg = DarkCanvasBg,
    cardBg = DarkCardBackground,
    cardBorder = DarkBorderColor,
    textPrimary = DarkTextPrimary,
    textSecondary = DarkTextSecondary,
    activePill = DarkSidebarActivePill,
    activePillText = DarkSidebarActiveText,
    inactiveNavText = DarkTextSecondary,
    badgeBg = DarkBadgeCardBg,
    badgeStroke = DarkBadgeCardStroke,
    accentPrimary = Color(0xFF3B82F6),
    blueRing = Color(0xFF1E293B),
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
    darkTheme: Boolean = false, // Defaults to macOS pure white theme as requested!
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
