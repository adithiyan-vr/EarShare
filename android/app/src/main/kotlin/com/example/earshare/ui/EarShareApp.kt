package com.example.earshare.ui

import android.Manifest
import android.app.Activity
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.media.projection.MediaProjectionManager
import android.os.Build
import android.provider.Settings
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.defaultMinSize
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.HelpOutline
import androidx.compose.material.icons.filled.CheckCircle
import androidx.compose.material.icons.filled.ErrorOutline
import androidx.compose.material.icons.filled.Headphones
import androidx.compose.material.icons.filled.QrCodeScanner
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.Share
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Slider
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import com.example.earshare.R
import com.example.earshare.audio.CapabilityResult
import com.example.earshare.audio.CapabilitySnapshot
import com.example.earshare.audio.DirectShareStatus
import com.example.earshare.audio.ShareMethodId
import com.example.earshare.audio.SupportStatus
import com.example.earshare.network.ListenAlongClientState
import com.example.earshare.network.ListenConnectionPhase
import com.example.earshare.ui.theme.DangerDark
import com.example.earshare.ui.theme.SuccessDark
import com.example.earshare.ui.theme.WarningDark
import kotlin.math.roundToInt

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun EarShareApp(
    viewModel: EarShareViewModel = viewModel(),
) {
    val selectedTab by viewModel.selectedTab.collectAsStateWithLifecycle()
    val capabilities by viewModel.capabilities.collectAsStateWithLifecycle()
    val directStatus by viewModel.directShareStatus.collectAsStateWithLifecycle()
    val listenState by viewModel.listenAlongState.collectAsStateWithLifecycle()
    val joinUrl by viewModel.joinUrlInput.collectAsStateWithLifecycle()
    val deviceName by viewModel.deviceNameInput.collectAsStateWithLifecycle()
    val isScanningQr by viewModel.isScanningQr.collectAsStateWithLifecycle()

    Scaffold(
        topBar = {
            TopAppBar(
                title = {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Image(
                            painter = painterResource(id = R.drawable.ic_earshare_logo),
                            contentDescription = "EarShare logo",
                            modifier = Modifier.size(34.dp),
                        )
                        Spacer(modifier = Modifier.width(12.dp))
                        Column {
                            Text("EarShare", style = MaterialTheme.typography.titleLarge, fontWeight = FontWeight.Bold)
                            Text(
                                "Honest multi-earphone audio",
                                style = MaterialTheme.typography.bodySmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                            )
                        }
                    }
                },
            )
        },
        bottomBar = {
            NavigationBar {
                NavigationBarItem(
                    selected = selectedTab == EarShareTab.Check,
                    onClick = { viewModel.selectTab(EarShareTab.Check) },
                    icon = { Icon(Icons.Default.Headphones, contentDescription = null) },
                    label = { Text("Check") },
                )
                NavigationBarItem(
                    selected = selectedTab == EarShareTab.Share,
                    onClick = { viewModel.selectTab(EarShareTab.Share) },
                    icon = { Icon(Icons.Default.Share, contentDescription = null) },
                    label = { Text("Share") },
                )
                NavigationBarItem(
                    selected = selectedTab == EarShareTab.Join,
                    onClick = { viewModel.selectTab(EarShareTab.Join) },
                    icon = { Icon(Icons.Default.QrCodeScanner, contentDescription = null) },
                    label = { Text("Join") },
                )
            }
        },
    ) { innerPadding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(innerPadding)
                .padding(horizontal = 16.dp)
                .verticalScroll(rememberScrollState()),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            Spacer(modifier = Modifier.height(4.dp))
            when (selectedTab) {
                EarShareTab.Check -> CapabilityCheckScreen(
                    snapshot = capabilities,
                    onRefresh = viewModel::refreshCapabilities,
                    onOpenShare = { viewModel.selectTab(EarShareTab.Share) },
                    onOpenJoin = { viewModel.selectTab(EarShareTab.Join) },
                )
                EarShareTab.Share -> ShareScreen(
                    snapshot = capabilities,
                    directStatus = directStatus,
                    onStartDirectShare = viewModel::startDirectShare,
                    onStopDirectShare = viewModel::stopDirectShare,
                    onVolumeChange = viewModel::setDirectShareVolume,
                    onDelayChange = viewModel::setDirectShareDelayMs,
                    onGoToJoin = { viewModel.selectTab(EarShareTab.Join) },
                )
                EarShareTab.Join -> JoinListenAlongScreen(
                    state = listenState,
                    joinUrl = joinUrl,
                    deviceName = deviceName,
                    isScanningQr = isScanningQr,
                    onUrlChange = viewModel::updateJoinUrl,
                    onDeviceNameChange = viewModel::updateDeviceName,
                    onToggleScan = viewModel::setScanningQr,
                    onQrScanned = viewModel::onQrScanned,
                    onConnect = viewModel::connectListenAlong,
                    onDisconnect = viewModel::disconnectListenAlong,
                    onVolumeChange = viewModel::setListenAlongVolume,
                )
            }
            Spacer(modifier = Modifier.height(16.dp))
        }
    }
}

@Composable
private fun CapabilityCheckScreen(
    snapshot: CapabilitySnapshot,
    onRefresh: () -> Unit,
    onOpenShare: () -> Unit,
    onOpenJoin: () -> Unit,
) {
    Card(
        shape = RoundedCornerShape(12.dp),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface),
        modifier = Modifier.fillMaxWidth(),
    ) {
        Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text("Check my phone", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                OutlinedButton(
                    onClick = onRefresh,
                    modifier = Modifier.defaultMinSize(minHeight = 48.dp),
                ) {
                    Icon(Icons.Default.Refresh, contentDescription = null, modifier = Modifier.size(18.dp))
                    Spacer(modifier = Modifier.width(6.dp))
                    Text("Refresh")
                }
            }
            Text(snapshot.androidVersionLabel, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Text(
                if (snapshot.outputs.allNames.isEmpty()) "No external earphones detected yet."
                else "Connected: ${snapshot.outputs.allNames.joinToString(", ")}",
                style = MaterialTheme.typography.bodyMedium,
            )
        }
    }

    snapshot.methods.forEach { method ->
        CapabilityCard(method, onOpenShare, onOpenJoin)
    }
}

@Composable
private fun CapabilityCard(
    item: CapabilityResult,
    onOpenShare: () -> Unit,
    onOpenJoin: () -> Unit,
) {
    val (statusLabel, statusColor, icon) = when (item.status) {
        SupportStatus.Works -> Triple("Works", SuccessDark, Icons.Default.CheckCircle)
        SupportStatus.Unknown -> Triple("Unknown", WarningDark, Icons.AutoMirrored.Filled.HelpOutline)
        SupportStatus.NotSupported -> Triple("Not supported", DangerDark, Icons.Default.ErrorOutline)
    }

    Card(
        shape = RoundedCornerShape(12.dp),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface),
        modifier = Modifier.fillMaxWidth(),
    ) {
        Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text(item.title, style = MaterialTheme.typography.titleSmall, fontWeight = FontWeight.SemiBold)
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Icon(icon, contentDescription = statusLabel, tint = statusColor, modifier = Modifier.size(18.dp))
                    Spacer(modifier = Modifier.width(4.dp))
                    Text(statusLabel, color = statusColor, style = MaterialTheme.typography.labelLarge)
                }
            }
            Text(item.reason, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)

            if (item.methodId == ShareMethodId.ListenAlong) {
                Button(
                    onClick = onOpenJoin,
                    modifier = Modifier.fillMaxWidth().defaultMinSize(minHeight = 48.dp),
                    shape = RoundedCornerShape(8.dp),
                ) {
                    Text("Open Listen Along")
                }
            } else if (item.status != SupportStatus.NotSupported) {
                OutlinedButton(
                    onClick = onOpenShare,
                    modifier = Modifier.fillMaxWidth().defaultMinSize(minHeight = 48.dp),
                    shape = RoundedCornerShape(8.dp),
                ) {
                    Text("Open Share options")
                }
            }
        }
    }
}

@Composable
private fun ShareScreen(
    snapshot: CapabilitySnapshot,
    directStatus: DirectShareStatus,
    onStartDirectShare: (Int, Intent) -> Unit,
    onStopDirectShare: () -> Unit,
    onVolumeChange: (Float) -> Unit,
    onDelayChange: (Int) -> Unit,
    onGoToJoin: () -> Unit,
) {
    val context = LocalContext.current
    val leAudio = snapshot.methods.firstOrNull { it.methodId == ShareMethodId.BuiltInLeAudio }
    val wiredBt = snapshot.methods.firstOrNull { it.methodId == ShareMethodId.WiredPlusBluetooth }

    val mediaProjectionLauncher = rememberLauncherForActivityResult(
        contract = ActivityResultContracts.StartActivityForResult(),
    ) { result ->
        if (result.resultCode == Activity.RESULT_OK && result.data != null) {
            onStartDirectShare(result.resultCode, result.data!!)
        }
    }

    val audioPermLauncher = rememberLauncherForActivityResult(
        contract = ActivityResultContracts.RequestPermission(),
    ) { granted ->
        if (granted) {
            val mgr = context.getSystemService(Context.MEDIA_PROJECTION_SERVICE) as MediaProjectionManager
            mediaProjectionLauncher.launch(mgr.createScreenCaptureIntent())
        }
    }

    if (leAudio?.status == SupportStatus.NotSupported && wiredBt?.status == SupportStatus.NotSupported) {
        Card(
            shape = RoundedCornerShape(12.dp),
            colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface),
            modifier = Modifier.fillMaxWidth(),
        ) {
            Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                Text("This phone can't play to both devices. Try Listen Along.", style = MaterialTheme.typography.titleMedium)
                Text(
                    "Connect both Bluetooth and wired earphones to test wired + Bluetooth capture, or join a Windows laptop with Listen Along.",
                    style = MaterialTheme.typography.bodyMedium,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
                Button(
                    onClick = onGoToJoin,
                    modifier = Modifier.fillMaxWidth().defaultMinSize(minHeight = 48.dp),
                    shape = RoundedCornerShape(8.dp),
                ) {
                    Text("Open Listen Along")
                }
            }
        }
    }

    if (leAudio != null && leAudio.status != SupportStatus.NotSupported) {
        Card(
            shape = RoundedCornerShape(12.dp),
            colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface),
            modifier = Modifier.fillMaxWidth(),
        ) {
            Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                Text("Built-in LE Audio sharing", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                Text(leAudio.reason, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                OutlinedButton(
                    onClick = { context.startActivity(Intent(Settings.ACTION_BLUETOOTH_SETTINGS)) },
                    modifier = Modifier.fillMaxWidth().defaultMinSize(minHeight = 48.dp),
                    shape = RoundedCornerShape(8.dp),
                ) {
                    Text("Open Bluetooth settings")
                }
            }
        }
    }

    if (wiredBt != null && wiredBt.status != SupportStatus.NotSupported) {
        Card(
            shape = RoundedCornerShape(12.dp),
            colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface),
            modifier = Modifier.fillMaxWidth(),
        ) {
            Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                Text("Wired + Bluetooth (experimental)", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                Text(directStatus.statusMessage, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)

                Text("Wired earphone volume: ${(directStatus.volume * 100).roundToInt()}%")
                Slider(
                    value = directStatus.volume,
                    onValueChange = onVolumeChange,
                    valueRange = 0f..1f,
                )

                Text("Sync delay: ${directStatus.delayMs} ms")
                Slider(
                    value = directStatus.delayMs.toFloat(),
                    onValueChange = { onDelayChange(it.roundToInt()) },
                    valueRange = 0f..500f,
                )

                Button(
                    onClick = {
                        if (directStatus.isActive) {
                            onStopDirectShare()
                        } else {
                            val hasRecord = ContextCompat.checkSelfPermission(
                                context,
                                Manifest.permission.RECORD_AUDIO,
                            ) == PackageManager.PERMISSION_GRANTED
                            if (hasRecord) {
                                val mgr = context.getSystemService(Context.MEDIA_PROJECTION_SERVICE) as MediaProjectionManager
                                mediaProjectionLauncher.launch(mgr.createScreenCaptureIntent())
                            } else {
                                audioPermLauncher.launch(Manifest.permission.RECORD_AUDIO)
                            }
                        }
                    },
                    modifier = Modifier.fillMaxWidth().defaultMinSize(minHeight = 48.dp),
                    shape = RoundedCornerShape(8.dp),
                ) {
                    Text(if (directStatus.isActive) "Stop sharing" else "Start wired + Bluetooth test")
                }
            }
        }
    }
}

@Composable
private fun JoinListenAlongScreen(
    state: ListenAlongClientState,
    joinUrl: String,
    deviceName: String,
    isScanningQr: Boolean,
    onUrlChange: (String) -> Unit,
    onDeviceNameChange: (String) -> Unit,
    onToggleScan: (Boolean) -> Unit,
    onQrScanned: (String) -> Unit,
    onConnect: () -> Unit,
    onDisconnect: () -> Unit,
    onVolumeChange: (Float) -> Unit,
) {
    val context = LocalContext.current
    val cameraPermLauncher = rememberLauncherForActivityResult(
        contract = ActivityResultContracts.RequestPermission(),
    ) { granted ->
        if (granted) onToggleScan(true)
    }

    Card(
        shape = RoundedCornerShape(12.dp),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface),
        modifier = Modifier.fillMaxWidth(),
    ) {
        Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Text("Join Listen Along", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
            Text(
                "Same Wi-Fi only · Local unencrypted stream · Wired earphones on this phone give the least delay.",
                style = MaterialTheme.typography.bodySmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )

            OutlinedButton(
                onClick = {
                    if (isScanningQr) {
                        onToggleScan(false)
                    } else {
                        val hasCam = ContextCompat.checkSelfPermission(context, Manifest.permission.CAMERA) ==
                            PackageManager.PERMISSION_GRANTED
                        if (hasCam) onToggleScan(true) else cameraPermLauncher.launch(Manifest.permission.CAMERA)
                    }
                },
                modifier = Modifier.fillMaxWidth().defaultMinSize(minHeight = 48.dp),
                shape = RoundedCornerShape(8.dp),
            ) {
                Icon(Icons.Default.QrCodeScanner, contentDescription = null)
                Spacer(modifier = Modifier.width(8.dp))
                Text(if (isScanningQr) "Close QR scanner" else "Scan host QR code")
            }

            if (isScanningQr) {
                QrScannerView(onQrDetected = onQrScanned)
            }

            OutlinedTextField(
                value = joinUrl,
                onValueChange = onUrlChange,
                label = { Text("Host join link") },
                placeholder = { Text("http://192.168.1.42:47890/join?t=...") },
                singleLine = true,
                modifier = Modifier.fillMaxWidth(),
            )

            OutlinedTextField(
                value = deviceName,
                onValueChange = onDeviceNameChange,
                label = { Text("Your name (shown to host)") },
                singleLine = true,
                modifier = Modifier.fillMaxWidth(),
            )

            val isActive = state.phase == ListenConnectionPhase.Connecting ||
                state.phase == ListenConnectionPhase.WaitingApproval ||
                state.phase == ListenConnectionPhase.Listening

            Button(
                onClick = { if (isActive) onDisconnect() else onConnect() },
                modifier = Modifier.fillMaxWidth().defaultMinSize(minHeight = 48.dp),
                shape = RoundedCornerShape(8.dp),
            ) {
                Text(if (isActive) "Stop listening" else "Listen")
            }

            Text("Volume: ${(state.volume * 100).roundToInt()}%", style = MaterialTheme.typography.bodyMedium)
            Slider(
                value = state.volume,
                onValueChange = onVolumeChange,
                valueRange = 0f..1f,
            )

            Text(
                "Status: ${state.statusText}",
                style = MaterialTheme.typography.bodyMedium,
                color = when (state.phase) {
                    ListenConnectionPhase.Listening -> SuccessDark
                    ListenConnectionPhase.WaitingApproval, ListenConnectionPhase.Connecting -> WarningDark
                    ListenConnectionPhase.Error -> DangerDark
                    ListenConnectionPhase.Disconnected -> MaterialTheme.colorScheme.onSurfaceVariant
                },
            )
        }
    }
}
