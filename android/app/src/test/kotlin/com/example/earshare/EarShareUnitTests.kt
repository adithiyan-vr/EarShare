package com.example.earshare

import android.os.Build
import com.example.earshare.audio.AudioConstants
import com.example.earshare.audio.AudioMath
import com.example.earshare.audio.CapabilityChecker
import com.example.earshare.audio.ConnectedOutputSummary
import com.example.earshare.audio.ShareMethodId
import com.example.earshare.audio.SupportStatus
import com.example.earshare.network.ListenAlongClient
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Test
import java.nio.ByteBuffer
import java.nio.ByteOrder

class EarShareUnitTests {

    @Test
    fun audioMath_clampsGainAndDelaySafely() {
        assertEquals(0.0f, AudioMath.clampGain(-0.5f), 0.0001f)
        assertEquals(1.0f, AudioMath.clampGain(2.5f), 0.0001f)
        assertEquals(0.30f, AudioConstants.DEFAULT_START_VOLUME, 0.0001f)

        assertEquals(0, AudioMath.clampDelayMs(-50))
        assertEquals(500, AudioMath.clampDelayMs(900))
        assertEquals(140, AudioMath.clampDelayMs(140))
    }

    @Test
    fun parseListenAlongPacket_readsHeaderAndPayload() {
        val packet = ByteArray(AudioConstants.LISTEN_ALONG_FRAME_BYTES)
        ByteBuffer.wrap(packet, 0, 12)
            .order(ByteOrder.LITTLE_ENDIAN)
            .putInt(42)
            .putLong(1_234_567L)

        val parsed = AudioMath.parseListenAlongPacket(packet)
        assertNotNull(parsed)
        assertEquals(42L, parsed!!.sequence)
        assertEquals(1_234_567L, parsed.captureTimeUs)
        assertEquals(AudioConstants.LISTEN_ALONG_PCM_BYTES, parsed.pcmBytes.size)
    }

    @Test
    fun capabilityChecker_neverMarksWiredPlusBtAsSupportedWithoutHardwareTest() {
        val summary = ConnectedOutputSummary(
            hasBluetoothClassic = true,
            hasWiredOrUsb = true,
            hasBleAudioDevice = false,
            wiredDeviceName = "Wired Headphones",
            bluetoothDeviceName = "My Buds",
            allNames = listOf("Bluetooth: My Buds", "Wired/USB: Wired Headphones"),
        )

        val results = CapabilityChecker.evaluateMethods(
            sdkInt = Build.VERSION_CODES.TIRAMISU,
            summary = summary,
            leBroadcastSupported = false,
        )

        val builtIn = results.first { it.methodId == ShareMethodId.BuiltInLeAudio }
        val wiredBt = results.first { it.methodId == ShareMethodId.WiredPlusBluetooth }
        val listenAlong = results.first { it.methodId == ShareMethodId.ListenAlong }

        assertEquals(SupportStatus.NotSupported, builtIn.status)
        assertEquals(SupportStatus.Unknown, wiredBt.status)
        assertEquals(SupportStatus.Works, listenAlong.status)
    }

    @Test
    fun parseJoinUrl_extractsHostPortAndToken() {
        val parsed = ListenAlongClient.parseJoinUrl("http://192.168.1.42:47890/join?t=AbC_123-xy")
        assertNotNull(parsed)
        assertEquals("192.168.1.42", parsed!!.host)
        assertEquals(47890, parsed.port)
        assertEquals("AbC_123-xy", parsed.token)

        assertNull(ListenAlongClient.parseJoinUrl("http://192.168.1.42:47890/join"))
        assertNull(ListenAlongClient.parseJoinUrl("not a url"))
    }
}
