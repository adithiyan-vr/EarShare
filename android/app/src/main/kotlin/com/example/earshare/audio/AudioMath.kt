package com.example.earshare.audio

import java.nio.ByteBuffer
import java.nio.ByteOrder

object AudioConstants {
    const val SAMPLE_RATE_HZ = 48_000
    const val CHANNELS = 2
    const val DEFAULT_START_VOLUME = 0.30f
    const val MIN_GAIN = 0.0f
    const val MAX_GAIN = 1.0f
    const val MIN_DELAY_MS = 0
    const val MAX_DELAY_MS = 500
    const val LISTEN_ALONG_HEADER_BYTES = 12
    const val LISTEN_ALONG_PCM_BYTES = 3840
    const val LISTEN_ALONG_FRAME_BYTES = LISTEN_ALONG_HEADER_BYTES + LISTEN_ALONG_PCM_BYTES
}

data class ListenAlongPacket(
    val sequence: Long,
    val captureTimeUs: Long,
    val pcmBytes: ByteArray,
)

object AudioMath {
    fun clampGain(gain: Float): Float = gain.coerceIn(AudioConstants.MIN_GAIN, AudioConstants.MAX_GAIN)

    fun clampDelayMs(delayMs: Int): Int = delayMs.coerceIn(AudioConstants.MIN_DELAY_MS, AudioConstants.MAX_DELAY_MS)

    fun parseListenAlongPacket(bytes: ByteArray): ListenAlongPacket? {
        if (bytes.size < AudioConstants.LISTEN_ALONG_FRAME_BYTES) return null
        val header = ByteBuffer.wrap(bytes, 0, AudioConstants.LISTEN_ALONG_HEADER_BYTES)
            .order(ByteOrder.LITTLE_ENDIAN)
        val seq = header.int.toLong() and 0xFFFF_FFFFL
        val captureTimeUs = header.long
        val pcm = bytes.copyOfRange(AudioConstants.LISTEN_ALONG_HEADER_BYTES, bytes.size)
        return ListenAlongPacket(seq, captureTimeUs, pcm)
    }

    fun applyGainToPcm16(pcmBytes: ByteArray, gain: Float): ByteArray {
        val clamped = clampGain(gain)
        if (clamped >= 0.999f) return pcmBytes
        val out = ByteArray(pcmBytes.size)
        val inBuf = ByteBuffer.wrap(pcmBytes).order(ByteOrder.LITTLE_ENDIAN)
        val outBuf = ByteBuffer.wrap(out).order(ByteOrder.LITTLE_ENDIAN)
        val sampleCount = pcmBytes.size / 2
        for (i in 0 until sampleCount) {
            val scaled = (inBuf.short * clamped).toInt().coerceIn(Short.MIN_VALUE.toInt(), Short.MAX_VALUE.toInt())
            outBuf.putShort(scaled.toShort())
        }
        return out
    }
}
