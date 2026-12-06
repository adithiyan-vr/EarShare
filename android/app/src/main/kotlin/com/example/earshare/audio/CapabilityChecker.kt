package com.example.earshare.audio

import android.bluetooth.BluetoothAdapter
import android.bluetooth.BluetoothManager
import android.bluetooth.BluetoothStatusCodes
import android.content.Context
import android.media.AudioDeviceInfo
import android.media.AudioManager
import android.os.Build

enum class SupportStatus {
    Works,
    NotSupported,
    Unknown,
}

enum class ShareMethodId {
    BuiltInLeAudio,
    WiredPlusBluetooth,
    ListenAlong,
}

data class CapabilityResult(
    val methodId: ShareMethodId,
    val title: String,
    val status: SupportStatus,
    val reason: String,
)

data class ConnectedOutputSummary(
    val hasBluetoothClassic: Boolean,
    val hasWiredOrUsb: Boolean,
    val hasBleAudioDevice: Boolean,
    val wiredDeviceName: String?,
    val bluetoothDeviceName: String?,
    val allNames: List<String>,
)

data class CapabilitySnapshot(
    val androidVersionLabel: String,
    val outputs: ConnectedOutputSummary,
    val methods: List<CapabilityResult>,
)

object CapabilityChecker {

    fun inspect(context: Context): CapabilitySnapshot {
        val audioManager = context.getSystemService(Context.AUDIO_SERVICE) as AudioManager
        val devices = audioManager.getDevices(AudioManager.GET_DEVICES_OUTPUTS)

        var hasBtClassic = false
        var hasWiredOrUsb = false
        var hasBleDevice = false
        var wiredName: String? = null
        var btName: String? = null
        val names = mutableListOf<String>()

        for (device in devices) {
            val label = device.productName?.toString()?.takeIf { it.isNotBlank() } ?: typeLabel(device.type)
            when (device.type) {
                AudioDeviceInfo.TYPE_BLUETOOTH_A2DP -> {
                    hasBtClassic = true
                    if (btName == null) btName = label
                    names.add("Bluetooth: $label")
                }
                AudioDeviceInfo.TYPE_WIRED_HEADSET,
                AudioDeviceInfo.TYPE_WIRED_HEADPHONES,
                AudioDeviceInfo.TYPE_USB_HEADSET,
                AudioDeviceInfo.TYPE_USB_DEVICE -> {
                    hasWiredOrUsb = true
                    if (wiredName == null) wiredName = label
                    names.add("Wired/USB: $label")
                }
                AudioDeviceInfo.TYPE_BLE_HEADSET,
                AudioDeviceInfo.TYPE_BLE_SPEAKER,
                AudioDeviceInfo.TYPE_BLE_BROADCAST -> {
                    hasBleDevice = true
                    if (btName == null) btName = label
                    names.add("LE Audio: $label")
                }
            }
        }

        val btManager = context.getSystemService(Context.BLUETOOTH_SERVICE) as? BluetoothManager
        val adapter = btManager?.adapter
        val leBroadcastSupported = checkLeBroadcastSupport(adapter)

        val summary = ConnectedOutputSummary(
            hasBluetoothClassic = hasBtClassic,
            hasWiredOrUsb = hasWiredOrUsb,
            hasBleAudioDevice = hasBleDevice,
            wiredDeviceName = wiredName,
            bluetoothDeviceName = btName,
            allNames = names.distinct(),
        )

        val methods = evaluateMethods(
            sdkInt = Build.VERSION.SDK_INT,
            summary = summary,
            leBroadcastSupported = leBroadcastSupported,
        )

        return CapabilitySnapshot(
            androidVersionLabel = "Android ${Build.VERSION.RELEASE} (API ${Build.VERSION.SDK_INT})",
            outputs = summary,
            methods = methods,
        )
    }

    fun evaluateMethods(
        sdkInt: Int,
        summary: ConnectedOutputSummary,
        leBroadcastSupported: Boolean?,
    ): List<CapabilityResult> {
        val builtIn = when {
            sdkInt < Build.VERSION_CODES.TIRAMISU -> CapabilityResult(
                methodId = ShareMethodId.BuiltInLeAudio,
                title = "Built-in sharing (LE Audio)",
                status = SupportStatus.NotSupported,
                reason = "Requires Android 13 or newer with LE Audio hardware.",
            )
            leBroadcastSupported == true -> CapabilityResult(
                methodId = ShareMethodId.BuiltInLeAudio,
                title = "Built-in sharing (LE Audio)",
                status = SupportStatus.Works,
                reason = "Your phone reports LE Audio broadcast support. Use Android's built-in audio sharing screen.",
            )
            leBroadcastSupported == false -> CapabilityResult(
                methodId = ShareMethodId.BuiltInLeAudio,
                title = "Built-in sharing (LE Audio)",
                status = SupportStatus.NotSupported,
                reason = "This phone's Bluetooth hardware does not report LE Audio broadcast support.",
            )
            else -> CapabilityResult(
                methodId = ShareMethodId.BuiltInLeAudio,
                title = "Built-in sharing (LE Audio)",
                status = SupportStatus.Unknown,
                reason = "Turn on Bluetooth and connect LE Audio earphones to check built-in sharing.",
            )
        }

        // RULES.md: Never mark Wired + Bluetooth as supported until verified on real hardware.
        val wiredPlusBt = if (summary.hasWiredOrUsb && (summary.hasBluetoothClassic || summary.hasBleAudioDevice)) {
            CapabilityResult(
                methodId = ShareMethodId.WiredPlusBluetooth,
                title = "Wired + Bluetooth (experimental)",
                status = SupportStatus.Unknown,
                reason = "Both outputs are connected, but some apps block capture and Android may ignore preferred routing.",
            )
        } else {
            CapabilityResult(
                methodId = ShareMethodId.WiredPlusBluetooth,
                title = "Wired + Bluetooth (experimental)",
                status = SupportStatus.NotSupported,
                reason = "Connect both a Bluetooth pair and wired/USB earphones first.",
            )
        }

        val listenAlong = CapabilityResult(
            methodId = ShareMethodId.ListenAlong,
            title = "Listen Along (Wi-Fi)",
            status = SupportStatus.Works,
            reason = "Join a Windows EarShare host on the same Wi-Fi by scanning its QR code.",
        )

        return listOf(builtIn, wiredPlusBt, listenAlong)
    }

    private fun checkLeBroadcastSupport(adapter: BluetoothAdapter?): Boolean? {
        if (adapter == null || !adapter.isEnabled) return null
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU) return false
        return try {
            adapter.isLeAudioBroadcastSourceSupported == BluetoothStatusCodes.FEATURE_SUPPORTED
        } catch (_: Throwable) {
            null
        }
    }

    private fun typeLabel(type: Int): String = when (type) {
        AudioDeviceInfo.TYPE_BLUETOOTH_A2DP -> "Bluetooth audio"
        AudioDeviceInfo.TYPE_WIRED_HEADPHONES -> "Wired headphones"
        AudioDeviceInfo.TYPE_WIRED_HEADSET -> "Wired headset"
        AudioDeviceInfo.TYPE_USB_HEADSET, AudioDeviceInfo.TYPE_USB_DEVICE -> "USB audio"
        AudioDeviceInfo.TYPE_BLE_HEADSET, AudioDeviceInfo.TYPE_BLE_SPEAKER -> "LE Audio"
        else -> "Audio device"
    }
}
