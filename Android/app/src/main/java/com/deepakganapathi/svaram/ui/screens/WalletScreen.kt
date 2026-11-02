package com.deepakganapathi.svaram.ui.screens

import android.content.Intent
import android.net.Uri
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.AccountBalanceWallet
import androidx.compose.material.icons.filled.ArrowOutward
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.Warning
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.deepakganapathi.svaram.api.SvaramApiClient
import com.deepakganapathi.svaram.api.WalletInfo
import com.deepakganapathi.svaram.ui.theme.SvaramTheme
import kotlinx.coroutines.launch

@Composable
fun WalletScreen(
    apiClient: SvaramApiClient,
    modifier: Modifier = Modifier
) {
    val context = LocalContext.current
    val colors = SvaramTheme.colors
    val coroutineScope = rememberCoroutineScope()

    var walletInfo by remember { mutableStateOf<WalletInfo?>(null) }
    var isLoading by remember { mutableStateOf(false) }
    var errorMessage by remember { mutableStateOf<String?>(null) }

    fun refreshWallet() {
        coroutineScope.launch {
            isLoading = true
            errorMessage = null
            try {
                walletInfo = apiClient.fetchWallet()
            } catch (e: Exception) {
                errorMessage = e.message ?: "Unable to fetch wallet balance"
            } finally {
                isLoading = false
            }
        }
    }

    LaunchedEffect(Unit) {
        refreshWallet()
    }

    val totalMinutes = (walletInfo?.totalSeconds ?: 0) / 60
    val paidMinutes = (walletInfo?.paidSeconds ?: 0) / 60
    val trialMinutes = (walletInfo?.trialSeconds ?: 0) / 60
    val isLow = walletInfo?.isLowBalance ?: (totalMinutes < 30)

    fun openTopUpUrl() {
        try {
            val intent = Intent(Intent.ACTION_VIEW, Uri.parse("https://svaram.in/account/topup"))
            context.startActivity(intent)
        } catch (_: Exception) {}
    }

    Column(
        modifier = modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(16.dp)
    ) {
        // Header
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text(
                    text = "Wallet & Balance",
                    color = colors.textPrimary,
                    fontSize = 22.sp,
                    fontWeight = FontWeight.Bold
                )
                Text(
                    text = "Prepaid speech minutes. ₹1 = 60s speech.",
                    color = colors.textSecondary,
                    fontSize = 12.sp
                )
            }

            IconButton(
                onClick = { refreshWallet() },
                enabled = !isLoading
            ) {
                if (isLoading) {
                    CircularProgressIndicator(modifier = Modifier.size(20.dp), strokeWidth = 2.dp)
                } else {
                    Icon(Icons.Default.Refresh, contentDescription = "Refresh", tint = colors.textSecondary)
                }
            }
        }

        // Low Balance Banner
        if (isLow && walletInfo != null) {
            Card(
                modifier = Modifier.fillMaxWidth(),
                colors = CardDefaults.cardColors(
                    containerColor = if (colors.isDark) Color(0xFF382314) else Color(0xFFFFF7ED)
                ),
                shape = RoundedCornerShape(12.dp),
                border = BorderStroke(1.dp, if (colors.isDark) Color(0xFFF97316) else Color(0xFFFDBA74))
            ) {
                Row(
                    modifier = Modifier.padding(14.dp),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    Icon(
                        imageVector = Icons.Default.Warning,
                        contentDescription = "Warning",
                        tint = Color(0xFFEA580C),
                        modifier = Modifier.size(22.dp)
                    )
                    Column(modifier = Modifier.weight(1f)) {
                        Text(
                            text = "Low Balance",
                            fontSize = 13.sp,
                            fontWeight = FontWeight.SemiBold,
                            color = if (colors.isDark) Color(0xFFFED7AA) else Color(0xFF9A3412)
                        )
                        Text(
                            text = "You have under 30 minutes remaining. Top up to keep dictating uninterrupted.",
                            fontSize = 11.sp,
                            color = if (colors.isDark) Color(0xFFFED7AA).copy(alpha = 0.85f) else Color(0xFF9A3412).copy(alpha = 0.85f),
                            lineHeight = 15.sp
                        )
                    }
                    Button(
                        onClick = { openTopUpUrl() },
                        colors = ButtonDefaults.buttonColors(containerColor = Color(0xFFEA580C)),
                        contentPadding = PaddingValues(horizontal = 10.dp, vertical = 4.dp),
                        shape = RoundedCornerShape(8.dp)
                    ) {
                        Text("Top up", fontSize = 11.sp, color = Color.White)
                    }
                }
            }
        }

        // Balance Overview Card
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = colors.cardBg),
            shape = RoundedCornerShape(14.dp),
            border = BorderStroke(1.dp, colors.cardBorder)
        ) {
            Column(
                modifier = Modifier.padding(18.dp),
                verticalArrangement = Arrangement.spacedBy(14.dp)
            ) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column {
                        Row(
                            verticalAlignment = Alignment.Bottom,
                            horizontalArrangement = Arrangement.spacedBy(6.dp)
                        ) {
                            Text(
                                text = "$totalMinutes",
                                fontSize = 36.sp,
                                fontWeight = FontWeight.Bold,
                                color = colors.textPrimary
                            )
                            Text(
                                text = "minutes left",
                                fontSize = 14.sp,
                                fontWeight = FontWeight.Medium,
                                color = colors.textSecondary,
                                modifier = Modifier.padding(bottom = 6.dp)
                            )
                        }
                        Text(
                            text = "₹$totalMinutes equivalent value (₹1 = 60s speech)",
                            fontSize = 11.sp,
                            color = colors.textSecondary
                        )
                    }

                    Button(
                        onClick = { openTopUpUrl() },
                        colors = ButtonDefaults.buttonColors(containerColor = colors.accentPrimary),
                        shape = RoundedCornerShape(8.dp),
                        contentPadding = PaddingValues(horizontal = 14.dp, vertical = 8.dp)
                    ) {
                        Text("Top Up", fontSize = 12.sp, color = Color.White, fontWeight = FontWeight.SemiBold)
                        Spacer(modifier = Modifier.width(4.dp))
                        Icon(Icons.Default.ArrowOutward, contentDescription = null, modifier = Modifier.size(14.dp))
                    }
                }

                HorizontalDivider(color = colors.cardBorder, thickness = 0.8.dp)

                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceEvenly
                ) {
                    Column(horizontalAlignment = Alignment.CenterHorizontally) {
                        Text(
                            text = "PAID BALANCE",
                            fontSize = 10.sp,
                            fontWeight = FontWeight.Bold,
                            color = colors.textSecondary,
                            letterSpacing = 0.8.sp
                        )
                        Text(
                            text = "$paidMinutes min",
                            fontSize = 15.sp,
                            fontWeight = FontWeight.SemiBold,
                            color = colors.textPrimary
                        )
                    }

                    Box(
                        modifier = Modifier
                            .width(1.dp)
                            .height(30.dp)
                            .background(colors.cardBorder)
                    )

                    Column(horizontalAlignment = Alignment.CenterHorizontally) {
                        Text(
                            text = "TRIAL BALANCE",
                            fontSize = 10.sp,
                            fontWeight = FontWeight.Bold,
                            color = colors.textSecondary,
                            letterSpacing = 0.8.sp
                        )
                        Text(
                            text = "$trialMinutes min",
                            fontSize = 15.sp,
                            fontWeight = FontWeight.SemiBold,
                            color = colors.textPrimary
                        )
                    }
                }
            }
        }

        // Top-Up Packs Section
        Text(
            text = "TOP-UP PACKS",
            color = colors.textSecondary,
            fontSize = 11.sp,
            fontWeight = FontWeight.Bold,
            letterSpacing = 1.sp
        )

        listOf(
            Triple("₹100 Starter Pack", "100 minutes of polished dictation", "₹100"),
            Triple("₹250 Popular Pack", "250 minutes of polished dictation", "₹250"),
            Triple("₹500 Pro Pack", "500 minutes of polished dictation", "₹500")
        ).forEach { (title, desc, price) ->
            Card(
                modifier = Modifier.fillMaxWidth(),
                colors = CardDefaults.cardColors(containerColor = colors.cardBg),
                shape = RoundedCornerShape(12.dp),
                border = BorderStroke(1.dp, colors.cardBorder)
            ) {
                Row(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(14.dp),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text(text = title, fontSize = 14.sp, fontWeight = FontWeight.SemiBold, color = colors.textPrimary)
                        Text(text = desc, fontSize = 11.sp, color = colors.textSecondary)
                    }
                    OutlinedButton(
                        onClick = { openTopUpUrl() },
                        shape = RoundedCornerShape(8.dp),
                        contentPadding = PaddingValues(horizontal = 12.dp, vertical = 4.dp)
                    ) {
                        Text(price, fontSize = 12.sp, color = colors.accentPrimary, fontWeight = FontWeight.SemiBold)
                    }
                }
            }
        }
    }
}
