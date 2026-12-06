package com.example.earshare.network

import android.media.AudioAttributes
import android.media.AudioFormat
import android.media.AudioTrack
import com.example.earshare.audio.AudioConstants
import com.example.earshare.audio.AudioMath
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.ByteArrayOutputStream
import java.io.EOFException
import java.io.InputStream
import java.net.InetSocketAddress
import java.net.Socket
import java.net.URI
import java.net.URLEncoder
import java.security.MessageDigest
import java.security.SecureRandom
import java.util.Base64
import kotlin.experimental.xor

enum class ListenConnectionPhase {
    Disconnected,
    Connecting,
    WaitingApproval,
    Listening,
    Error,
}

data class ListenAlongClientState(
    val phase: ListenConnectionPhase = ListenConnectionPhase.Disconnected,
    val hostName: String = "",
    val statusText: String = "Scan a Listen Along QR code or paste the link",
    val volume: Float = AudioConstants.DEFAULT_START_VOLUME,
)

/**
 * Native Android Listen Along receiver (FR-12).
 * Connects over local-network HTTP/WebSocket using RFC 6455 framing, receives
 * 48 kHz stereo 16-bit PCM frames (3852-byte packets), and plays through AudioTrack.
 */
class ListenAlongClient(
    private val scope: CoroutineScope,
) {
    private val _state = MutableStateFlow(ListenAlongClientState())
    val state: StateFlow<ListenAlongClientState> = _state.asStateFlow()

    private var job: Job? = null
    private var activeSocket: Socket? = null

    fun setVolume(volume: Float) {
        _state.value = _state.value.copy(volume = AudioMath.clampGain(volume))
    }

    fun connect(joinUrl: String, deviceName: String) {
        disconnect()

        val parsed = parseJoinUrl(joinUrl)
        if (parsed == null) {
            _state.value = _state.value.copy(
                phase = ListenConnectionPhase.Error,
                statusText = "Invalid link. Expected http://<laptop-ip>:<port>/join?t=<token>",
            )
            return
        }

        _state.value = _state.value.copy(
            phase = ListenConnectionPhase.Connecting,
            statusText = "Connecting to ${parsed.host}...",
        )

        job = scope.launch(Dispatchers.IO) {
            var track: AudioTrack? = null
            var socket: Socket? = null
            try {
                socket = Socket()
                activeSocket = socket
                socket.connect(InetSocketAddress(parsed.host, parsed.port), 5000)
                socket.soTimeout = 15000

                val safeName = URLEncoder.encode(deviceName.ifBlank { "Android phone" }, "UTF-8")
                val safeToken = URLEncoder.encode(parsed.token, "UTF-8")
                val wsPath = "/ws?t=$safeToken&name=$safeName"

                val keyBytes = ByteArray(16).also { SecureRandom().nextBytes(it) }
                val wsKey = Base64.getEncoder().encodeToString(keyBytes)

                val handshake = buildString {
                    append("GET $wsPath HTTP/1.1\r\n")
                    append("Host: ${parsed.host}:${parsed.port}\r\n")
                    append("Upgrade: websocket\r\n")
                    append("Connection: Upgrade\r\n")
                    append("Sec-WebSocket-Key: $wsKey\r\n")
                    append("Sec-WebSocket-Version: 13\r\n\r\n")
                }

                val out = socket.getOutputStream()
                out.write(handshake.toByteArray(Charsets.US_ASCII))
                out.flush()

                val input = BufferedInputStream(socket.getInputStream())
                val statusLine = readHttpHeaders(input)
                if (!statusLine.contains("101")) {
                    _state.value = _state.value.copy(
                        phase = ListenConnectionPhase.Error,
                        statusText = "Link expired or rejected by host ($statusLine).",
                    )
                    return@launch
                }

                val audioTrack = createAudioTrack()
                track = audioTrack
                audioTrack.play()

                while (isActive) {
                    val frame = readWebSocketFrame(input) ?: break
                    when (frame.opcode) {
                        0x1 -> handleStatusJson(frame.payload.toString(Charsets.UTF_8))
                        0x2 -> {
                            val packet = AudioMath.parseListenAlongPacket(frame.payload) ?: continue
                            val scaled = AudioMath.applyGainToPcm16(packet.pcmBytes, _state.value.volume)
                            audioTrack.write(scaled, 0, scaled.size)
                            if (_state.value.phase != ListenConnectionPhase.Listening) {
                                _state.value = _state.value.copy(
                                    phase = ListenConnectionPhase.Listening,
                                    statusText = "Listening on Wi-Fi",
                                )
                            }
                        }
                        0x8 -> break // Close
                        0x9 -> sendPong(out, frame.payload)
                    }
                }

                if (_state.value.phase != ListenConnectionPhase.Error) {
                    _state.value = _state.value.copy(
                        phase = ListenConnectionPhase.Disconnected,
                        statusText = "Disconnected from host",
                    )
                }
            } catch (_: Throwable) {
                _state.value = _state.value.copy(
                    phase = ListenConnectionPhase.Error,
                    statusText = "Your phone can't reach this laptop. Try a phone hotspot.",
                )
            } finally {
                try { track?.stop() } catch (_: Throwable) {}
                try { track?.release() } catch (_: Throwable) {}
                try { socket?.close() } catch (_: Throwable) {}
                activeSocket = null
            }
        }
    }

    fun disconnect() {
        job?.cancel()
        job = null
        try { activeSocket?.close() } catch (_: Throwable) {}
        activeSocket = null
        _state.value = _state.value.copy(
            phase = ListenConnectionPhase.Disconnected,
            statusText = "Disconnected",
        )
    }

    private fun handleStatusJson(jsonText: String) {
        try {
            val obj = JSONObject(jsonText)
            val hostName = obj.optString("hostName", _state.value.hostName)
            when (obj.optString("state")) {
                "waiting" -> _state.value = _state.value.copy(
                    phase = ListenConnectionPhase.WaitingApproval,
                    hostName = hostName,
                    statusText = "Waiting for host approval on $hostName...",
                )
                "approved" -> _state.value = _state.value.copy(
                    phase = ListenConnectionPhase.Listening,
                    hostName = hostName,
                    statusText = "Approved — playing from $hostName",
                )
                "denied" -> _state.value = _state.value.copy(
                    phase = ListenConnectionPhase.Error,
                    statusText = "Request denied by host.",
                )
                "removed" -> _state.value = _state.value.copy(
                    phase = ListenConnectionPhase.Disconnected,
                    statusText = "Removed by host.",
                )
                "full" -> _state.value = _state.value.copy(
                    phase = ListenConnectionPhase.Error,
                    statusText = obj.optString("reason", "Session is full (3 of 3 listeners)."),
                )
            }
        } catch (_: Throwable) {
            // Ignore malformed status packets.
        }
    }

    private fun createAudioTrack(): AudioTrack {
        val attrs = AudioAttributes.Builder()
            .setUsage(AudioAttributes.USAGE_MEDIA)
            .setContentType(AudioAttributes.CONTENT_TYPE_MUSIC)
            .setAllowedCapturePolicy(AudioAttributes.ALLOW_CAPTURE_BY_NONE)
            .build()

        val format = AudioFormat.Builder()
            .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
            .setSampleRate(AudioConstants.SAMPLE_RATE_HZ)
            .setChannelMask(AudioFormat.CHANNEL_OUT_STEREO)
            .build()

        val minBytes = AudioTrack.getMinBufferSize(
            AudioConstants.SAMPLE_RATE_HZ,
            AudioFormat.CHANNEL_OUT_STEREO,
            AudioFormat.ENCODING_PCM_16BIT,
        ).coerceAtLeast(AudioConstants.LISTEN_ALONG_PCM_BYTES * 4)

        return AudioTrack.Builder()
            .setAudioAttributes(attrs)
            .setAudioFormat(format)
            .setBufferSizeInBytes(minBytes)
            .setTransferMode(AudioTrack.MODE_STREAM)
            .build()
    }

    private data class WsFrame(val opcode: Int, val payload: ByteArray)

    private fun readHttpHeaders(input: InputStream): String {
        val sb = StringBuilder()
        var statusLine = ""
        while (true) {
            val b = input.read()
            if (b == -1) throw EOFException("Unexpected EOF during WebSocket handshake")
            sb.append(b.toChar())
            if (sb.endsWith("\r\n\r\n")) break
            if (statusLine.isEmpty() && sb.endsWith("\r\n")) {
                statusLine = sb.toString().trim()
            }
        }
        return statusLine
    }

    private fun readWebSocketFrame(input: InputStream): WsFrame? {
        val b0 = input.read()
        if (b0 == -1) return null
        val b1 = input.read()
        if (b1 == -1) return null

        val opcode = b0 and 0x0F
        val masked = (b1 and 0x80) != 0
        var len = (b1 and 0x7F).toLong()

        if (len == 126L) {
            val hi = input.read()
            val lo = input.read()
            if (hi == -1 || lo == -1) return null
            len = ((hi shl 8) or lo).toLong()
        } else if (len == 127L) {
            var v = 0L
            for (i in 0 until 8) {
                val b = input.read()
                if (b == -1) return null
                v = (v shl 8) or (b.toLong() and 0xFF)
            }
            len = v
        }

        val maskKey = if (masked) readExactly(input, 4) else null
        val payload = readExactly(input, len.toInt())
        if (maskKey != null) {
            for (i in payload.indices) {
                payload[i] = payload[i] xor maskKey[i % 4]
            }
        }
        return WsFrame(opcode, payload)
    }

    private fun readExactly(input: InputStream, count: Int): ByteArray {
        val buf = ByteArray(count)
        var offset = 0
        while (offset < count) {
            val read = input.read(buf, offset, count - offset)
            if (read == -1) throw EOFException("Unexpected EOF in WebSocket frame")
            offset += read
        }
        return buf
    }

    private fun sendPong(out: java.io.OutputStream, payload: ByteArray) {
        val mask = ByteArray(4).also { SecureRandom().nextBytes(it) }
        val baos = ByteArrayOutputStream()
        baos.write(0x8A) // FIN + Pong
        baos.write(0x80 or (payload.size and 0x7F))
        baos.write(mask)
        for (i in payload.indices) {
            baos.write((payload[i] xor mask[i % 4]).toInt())
        }
        out.write(baos.toByteArray())
        out.flush()
    }

    companion object {
        data class ParsedJoinUrl(val host: String, val port: Int, val token: String)

        fun parseJoinUrl(raw: String): ParsedJoinUrl? {
            return try {
                val uri = URI(raw.trim())
                val host = uri.host ?: return null
                val port = if (uri.port > 0) uri.port else 47890
                val query = uri.rawQuery ?: return null
                val token = query.split("&")
                    .mapNotNull { part ->
                        val kv = part.split("=", limit = 2)
                        if (kv.size == 2 && kv[0] == "t") kv[1] else null
                    }
                    .firstOrNull()
                    ?.takeIf { it.isNotBlank() } ?: return null
                ParsedJoinUrl(host, port, token)
            } catch (_: Throwable) {
                null
            }
        }
    }
}
