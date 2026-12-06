package com.example.earshare.ui

import android.app.Application
import android.content.Intent
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.example.earshare.audio.AudioConstants
import com.example.earshare.audio.AudioMath
import com.example.earshare.audio.CapabilityChecker
import com.example.earshare.audio.CapabilitySnapshot
import com.example.earshare.audio.DirectShareStatus
import com.example.earshare.audio.PlaybackCaptureService
import com.example.earshare.network.ListenAlongClient
import com.example.earshare.network.ListenAlongClientState
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch

enum class EarShareTab {
    Check,
    Share,
    Join,
}

class EarShareViewModel(application: Application) : AndroidViewModel(application) {

    private val listenAlongClient = ListenAlongClient(viewModelScope)

    private val _selectedTab = MutableStateFlow(EarShareTab.Check)
    val selectedTab: StateFlow<EarShareTab> = _selectedTab.asStateFlow()

    private val _capabilities = MutableStateFlow(CapabilityChecker.inspect(application))
    val capabilities: StateFlow<CapabilitySnapshot> = _capabilities.asStateFlow()

    val directShareStatus: StateFlow<DirectShareStatus> = PlaybackCaptureService.status
    val listenAlongState: StateFlow<ListenAlongClientState> = listenAlongClient.state

    private val _joinUrlInput = MutableStateFlow("")
    val joinUrlInput: StateFlow<String> = _joinUrlInput.asStateFlow()

    private val _deviceNameInput = MutableStateFlow(android.os.Build.MODEL ?: "Android phone")
    val deviceNameInput: StateFlow<String> = _deviceNameInput.asStateFlow()

    private val _isScanningQr = MutableStateFlow(false)
    val isScanningQr: StateFlow<Boolean> = _isScanningQr.asStateFlow()

    fun selectTab(tab: EarShareTab) {
        _selectedTab.value = tab
    }

    fun refreshCapabilities() {
        viewModelScope.launch {
            _capabilities.value = CapabilityChecker.inspect(getApplication())
        }
    }

    fun startDirectShare(resultCode: Int, data: Intent) {
        val context = getApplication<Application>()
        val serviceIntent = Intent(context, PlaybackCaptureService::class.java).apply {
            action = PlaybackCaptureService.ACTION_START
            putExtra(PlaybackCaptureService.EXTRA_RESULT_CODE, resultCode)
            putExtra(PlaybackCaptureService.EXTRA_RESULT_DATA, data)
        }
        context.startForegroundService(serviceIntent)
    }

    fun stopDirectShare() {
        val context = getApplication<Application>()
        val serviceIntent = Intent(context, PlaybackCaptureService::class.java).apply {
            action = PlaybackCaptureService.ACTION_STOP
        }
        context.startService(serviceIntent)
    }

    fun setDirectShareVolume(volume: Float) {
        PlaybackCaptureService.updateVolume(AudioMath.clampGain(volume))
    }

    fun setDirectShareDelayMs(delayMs: Int) {
        PlaybackCaptureService.updateDelayMs(AudioMath.clampDelayMs(delayMs))
    }

    fun updateJoinUrl(url: String) {
        _joinUrlInput.value = url
    }

    fun updateDeviceName(name: String) {
        _deviceNameInput.value = name.take(32)
    }

    fun setScanningQr(scanning: Boolean) {
        _isScanningQr.value = scanning
    }

    fun onQrScanned(url: String) {
        _isScanningQr.value = false
        _joinUrlInput.value = url
        listenAlongClient.connect(url, _deviceNameInput.value)
    }

    fun connectListenAlong() {
        listenAlongClient.connect(_joinUrlInput.value, _deviceNameInput.value)
    }

    fun disconnectListenAlong() {
        listenAlongClient.disconnect()
    }

    fun setListenAlongVolume(volume: Float) {
        listenAlongClient.setVolume(AudioMath.clampGain(volume))
    }

    override fun onCleared() {
        listenAlongClient.disconnect()
        super.onCleared()
    }
}
