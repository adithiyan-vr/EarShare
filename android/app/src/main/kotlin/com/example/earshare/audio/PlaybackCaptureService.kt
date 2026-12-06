package com.example.earshare.audio

import android.annotation.SuppressLint
import android.app.Activity
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.media.AudioAttributes
import android.media.AudioDeviceInfo
import android.media.AudioFormat
import android.media.AudioManager
import android.media.AudioPlaybackCaptureConfiguration
import android.media.AudioRecord
import android.media.AudioTrack
import android.media.projection.MediaProjection
import android.media.projection.MediaProjectionManager
import android.os.Build
import android.os.IBinder
import androidx.core.app.NotificationCompat
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

data class DirectShareStatus(
    val isActive: Boolean = false,
    val volume: Float = AudioConstants.DEFAULT_START_VOLUME,
    val delayMs: Int = 0,
    val statusMessage: String = "Idle",
)

/**
 * Experimental Spike S2 / FR-11 foreground service:
 * captures media playback via MediaProjection + AudioPlaybackCapture and
 * sends a delayed copy to the connected wired/USB headset using setPreferredDevice.
 * Marks its own AudioTrack ALLOW_CAPTURE_BY_NONE to avoid any feedback loop.
 */
class PlaybackCaptureService : Service() {

    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private var captureJob: Job? = null
    private var mediaProjection: MediaProjection? = null

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        when (intent?.action) {
            ACTION_STOP -> {
                stopCapture()
                stopSelf()
                return START_NOT_STICKY
            }
            ACTION_START -> {
                val resultCode = intent.getIntExtra(EXTRA_RESULT_CODE, Activity.RESULT_CANCELED)
                @Suppress("DEPRECATION")
                val data: Intent? = intent.getParcelableExtra(EXTRA_RESULT_DATA)
                if (resultCode != Activity.RESULT_OK || data == null) {
                    _status.value = _status.value.copy(
                        isActive = false,
                        statusMessage = "Screen/audio capture permission was cancelled.",
                    )
                    stopSelf()
                    return START_NOT_STICKY
                }

                ensureNotificationChannel()
                val notification = buildNotification()
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                    startForeground(
                        NOTIFICATION_ID,
                        notification,
                        ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION,
                    )
                } else {
                    startForeground(NOTIFICATION_ID, notification)
                }

                startCapture(resultCode, data)
            }
        }
        return START_NOT_STICKY
    }

    @SuppressLint("MissingPermission")
    private fun startCapture(resultCode: Int, data: Intent) {
        stopCapture()

        val projectionMgr = getSystemService(Context.MEDIA_PROJECTION_SERVICE) as MediaProjectionManager
        val projection = projectionMgr.getMediaProjection(resultCode, data)
        if (projection == null) {
            _status.value = _status.value.copy(
                isActive = false,
                statusMessage = "Could not start MediaProjection.",
            )
            stopSelf()
            return
        }
        mediaProjection = projection

        val audioManager = getSystemService(Context.AUDIO_SERVICE) as AudioManager
        val wiredTarget = audioManager.getDevices(AudioManager.GET_DEVICES_OUTPUTS).firstOrNull {
            it.type == AudioDeviceInfo.TYPE_WIRED_HEADPHONES ||
                it.type == AudioDeviceInfo.TYPE_WIRED_HEADSET ||
                it.type == AudioDeviceInfo.TYPE_USB_HEADSET ||
                it.type == AudioDeviceInfo.TYPE_USB_DEVICE
        }

        val config = AudioPlaybackCaptureConfiguration.Builder(projection)
            .addMatchingUsage(AudioAttributes.USAGE_MEDIA)
            .addMatchingUsage(AudioAttributes.USAGE_GAME)
            .build()

        val format = AudioFormat.Builder()
            .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
            .setSampleRate(AudioConstants.SAMPLE_RATE_HZ)
            .setChannelMask(AudioFormat.CHANNEL_IN_STEREO)
            .build()

        val minBuf = AudioRecord.getMinBufferSize(
            AudioConstants.SAMPLE_RATE_HZ,
            AudioFormat.CHANNEL_IN_STEREO,
            AudioFormat.ENCODING_PCM_16BIT,
        ).coerceAtLeast(AudioConstants.LISTEN_ALONG_PCM_BYTES)

        val recorder = AudioRecord.Builder()
            .setAudioFormat(format)
            .setBufferSizeInBytes(minBuf * 2)
            .setAudioPlaybackCaptureConfig(config)
            .build()

        val trackOutFormat = AudioFormat.Builder()
            .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
            .setSampleRate(AudioConstants.SAMPLE_RATE_HZ)
            .setChannelMask(AudioFormat.CHANNEL_OUT_STEREO)
            .build()

        val trackAttrs = AudioAttributes.Builder()
            .setUsage(AudioAttributes.USAGE_MEDIA)
            .setContentType(AudioAttributes.CONTENT_TYPE_MOVIE)
            .setAllowedCapturePolicy(AudioAttributes.ALLOW_CAPTURE_BY_NONE)
            .build()

        val trackMinBuf = AudioTrack.getMinBufferSize(
            AudioConstants.SAMPLE_RATE_HZ,
            AudioFormat.CHANNEL_OUT_STEREO,
            AudioFormat.ENCODING_PCM_16BIT,
        ).coerceAtLeast(AudioConstants.LISTEN_ALONG_PCM_BYTES)

        val track = AudioTrack.Builder()
            .setAudioAttributes(trackAttrs)
            .setAudioFormat(trackOutFormat)
            .setBufferSizeInBytes(trackMinBuf * 2)
            .setTransferMode(AudioTrack.MODE_STREAM)
            .build()

        if (wiredTarget != null) {
            track.setPreferredDevice(wiredTarget)
        }

        _status.value = _status.value.copy(
            isActive = true,
            volume = AudioConstants.DEFAULT_START_VOLUME,
            statusMessage = if (wiredTarget != null) {
                "Sharing to ${wiredTarget.productName ?: "wired earphones"}"
            } else {
                "Sharing (no wired headset detected; OS picks route)"
            },
        )

        captureJob = scope.launch {
            val chunkBytes = AudioConstants.LISTEN_ALONG_PCM_BYTES
            val readBuffer = ByteArray(chunkBytes)
            // Fixed max ring buffer for 0..500 ms delay (at 48kHz stereo 16-bit = 192,000 bytes/sec).
            val maxDelayBytes = (AudioConstants.SAMPLE_RATE_HZ * AudioConstants.CHANNELS * 2) / 2
            val delayRing = ByteArray(maxDelayBytes + chunkBytes)
            var writeIdx = 0
            var readIdx = 0
            var bufferedBytes = 0

            try {
                recorder.startRecording()
                track.play()

                while (isActive) {
                    val read = recorder.read(readBuffer, 0, readBuffer.size)
                    if (read <= 0) continue

                    val targetDelayBytes =
                        (AudioConstants.SAMPLE_RATE_HZ * AudioConstants.CHANNELS * 2L * _status.value.delayMs / 1000L)
                            .toInt()
                            .let { it - (it % 4) }

                    for (i in 0 until read) {
                        delayRing[writeIdx] = readBuffer[i]
                        writeIdx = (writeIdx + 1) % delayRing.size
                        if (bufferedBytes < delayRing.size - 1) {
                            bufferedBytes++
                        } else {
                            readIdx = (readIdx + 1) % delayRing.size
                        }
                    }

                    if (bufferedBytes > targetDelayBytes + read) {
                        val outChunk = ByteArray(read)
                        for (i in 0 until read) {
                            outChunk[i] = delayRing[readIdx]
                            readIdx = (readIdx + 1) % delayRing.size
                            bufferedBytes--
                        }
                        val scaled = AudioMath.applyGainToPcm16(outChunk, _status.value.volume)
                        track.write(scaled, 0, scaled.size)
                    }
                }
            } catch (ex: Throwable) {
                _status.value = _status.value.copy(
                    isActive = false,
                    statusMessage = "Capture stopped: ${ex.message ?: "unsupported by app or OS"}",
                )
            } finally {
                try { recorder.stop() } catch (_: Throwable) {}
                try { recorder.release() } catch (_: Throwable) {}
                try { track.stop() } catch (_: Throwable) {}
                try { track.release() } catch (_: Throwable) {}
            }
        }
    }

    private fun stopCapture() {
        captureJob?.cancel()
        captureJob = null
        mediaProjection?.stop()
        mediaProjection = null
        _status.value = _status.value.copy(isActive = false, statusMessage = "Idle")
    }

    private fun ensureNotificationChannel() {
        val manager = getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        val channel = NotificationChannel(
            CHANNEL_ID,
            "EarShare Audio Sharing",
            NotificationManager.IMPORTANCE_LOW,
        )
        manager.createNotificationChannel(channel)
    }

    private fun buildNotification(): Notification =
        NotificationCompat.Builder(this, CHANNEL_ID)
            .setSmallIcon(android.R.drawable.ic_lock_silent_mode_off)
            .setContentTitle("EarShare is sharing audio")
            .setContentText("Sending delayed copy to your second output")
            .setOngoing(true)
            .build()

    override fun onDestroy() {
        stopCapture()
        scope.cancel()
        super.onDestroy()
    }

    companion object {
        const val ACTION_START = "com.example.earshare.action.START_CAPTURE"
        const val ACTION_STOP = "com.example.earshare.action.STOP_CAPTURE"
        const val EXTRA_RESULT_CODE = "result_code"
        const val EXTRA_RESULT_DATA = "result_data"
        private const val CHANNEL_ID = "earshare_capture"
        private const val NOTIFICATION_ID = 4101

        private val _status = MutableStateFlow(DirectShareStatus())
        val status: StateFlow<DirectShareStatus> = _status.asStateFlow()

        fun updateVolume(volume: Float) {
            _status.value = _status.value.copy(volume = AudioMath.clampGain(volume))
        }

        fun updateDelayMs(delayMs: Int) {
            _status.value = _status.value.copy(delayMs = AudioMath.clampDelayMs(delayMs))
        }
    }
}
