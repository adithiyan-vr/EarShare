(() => {
  const params = new URLSearchParams(window.location.search);
  const token = params.get("t") || "";

  const hostLabel = document.getElementById("hostLabel");
  const deviceNameInput = document.getElementById("deviceName");
  const listenBtn = document.getElementById("listenBtn");
  const volumeSlider = document.getElementById("volumeSlider");
  const volumePct = document.getElementById("volumePct");
  const statusDot = document.getElementById("statusDot");
  const statusText = document.getElementById("statusText");

  let audioCtx = null;
  let gainNode = null;
  let socket = null;
  let nextPlayTime = 0;
  let lastSequence = null;
  let isListening = false;
  let jitterTargetSec = 0.09; // 90 ms (midpoint of 60..120 ms target)
  let sampleRateHz = 48000;

  function setStatus(level, text) {
    statusDot.className = "dot " + (level || "");
    statusText.textContent = "Connection: " + text;
  }

  function setButtonListening(active) {
    isListening = active;
    if (active) {
      listenBtn.textContent = "Stop listening";
      listenBtn.classList.add("stop");
    } else {
      listenBtn.textContent = "\u25B6 Listen";
      listenBtn.classList.remove("stop");
    }
  }

  async function loadHostInfo() {
    if (!token) {
      setStatus("err", "Missing session token");
      return;
    }
    try {
      const resp = await fetch("/api/info?t=" + encodeURIComponent(token));
      if (!resp.ok) {
        setStatus("err", "Session expired or invalid");
        return;
      }
      const info = await resp.json();
      hostLabel.textContent = "Connected to " + info.hostName;
      if (info.sampleRateHz) sampleRateHz = info.sampleRateHz;
      if (info.jitterMinMs && info.jitterMaxMs) {
        jitterTargetSec = ((info.jitterMinMs + info.jitterMaxMs) / 2) / 1000;
      }
    } catch {
      setStatus("warn", "Can't reach laptop — try a phone hotspot");
    }
  }

  function updateGain() {
    const pct = Number(volumeSlider.value);
    volumePct.textContent = pct + "%";
    if (gainNode && audioCtx) {
      gainNode.gain.setTargetAtTime(pct / 100, audioCtx.currentTime, 0.02);
    }
  }

  function stopSession(reasonText, level) {
    if (socket) {
      try { socket.close(); } catch {}
      socket = null;
    }
    if (audioCtx) {
      try { audioCtx.close(); } catch {}
      audioCtx = null;
      gainNode = null;
    }
    nextPlayTime = 0;
    lastSequence = null;
    setButtonListening(false);
    if (reasonText) setStatus(level || "", reasonText);
  }

  function handleBinaryFrame(arrayBuffer) {
    if (!audioCtx || !gainNode || arrayBuffer.byteLength <= 12) return;
    if (audioCtx.state === "suspended") {
      audioCtx.resume().catch(() => {});
    }

    const view = new DataView(arrayBuffer);
    const seq = view.getUint32(0, true);

    if (lastSequence !== null && seq !== lastSequence + 1) {
      setStatus("warn", "Buffering (packet gap)");
    } else {
      setStatus("good", "Good");
    }
    lastSequence = seq;

    const pcmBytes = arrayBuffer.byteLength - 12;
    const totalSamples = pcmBytes / 2;
    const frameCount = totalSamples / 2;
    const pcm16 = new Int16Array(arrayBuffer, 12, totalSamples);

    const audioBuffer = audioCtx.createBuffer(2, frameCount, sampleRateHz);
    const left = audioBuffer.getChannelData(0);
    const right = audioBuffer.getChannelData(1);

    for (let i = 0; i < frameCount; i++) {
      left[i] = pcm16[i * 2] / 32768;
      right[i] = pcm16[i * 2 + 1] / 32768;
    }

    const now = audioCtx.currentTime;
    // Keep jitter buffer within 60-120 ms target window without falling behind or growing unbounded.
    if (nextPlayTime < now + 0.015 || nextPlayTime > now + 0.28) {
      nextPlayTime = now + jitterTargetSec;
    }

    const src = audioCtx.createBufferSource();
    src.buffer = audioBuffer;
    src.connect(gainNode);
    src.start(nextPlayTime);
    nextPlayTime += audioBuffer.duration;
  }

  function startSession() {
    if (!token) {
      setStatus("err", "Invalid link");
      return;
    }

    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    // Use device default sample rate so iOS Safari and Android WebViews never throw NotSupportedError;
    // AudioBuffer(2, frameCount, 48000) resamples cleanly to hardware rate.
    audioCtx = new AudioCtx();
    gainNode = audioCtx.createGain();
    gainNode.gain.value = Number(volumeSlider.value) / 100;
    gainNode.connect(audioCtx.destination);
    if (audioCtx.state === "suspended") {
      audioCtx.resume().catch(() => {});
    }
    try {
      const unlock = audioCtx.createBufferSource();
      unlock.buffer = audioCtx.createBuffer(1, 1, audioCtx.sampleRate);
      unlock.connect(audioCtx.destination);
      unlock.start(0);
    } catch {}

    const proto = window.location.protocol === "https:" ? "wss:" : "ws:";
    const name = encodeURIComponent(deviceNameInput.value.trim() || "Phone listener");
    const wsUrl = `${proto}//${window.location.host}/ws?t=${encodeURIComponent(token)}&name=${name}`;

    setButtonListening(true);
    setStatus("warn", "Connecting...");

    socket = new WebSocket(wsUrl);
    socket.binaryType = "arraybuffer";

    socket.onmessage = (event) => {
      if (typeof event.data === "string") {
        try {
          const msg = JSON.parse(event.data);
          if (msg.type === "status") {
            if (msg.state === "waiting") {
              hostLabel.textContent = "Connected to " + msg.hostName;
              setStatus("warn", "Waiting for host approval");
            } else if (msg.state === "approved") {
              setStatus("good", "Approved — starting audio");
            } else if (msg.state === "denied") {
              stopSession("Request denied by host", "err");
            } else if (msg.state === "removed") {
              stopSession("Removed by host", "warn");
            } else if (msg.state === "full") {
              stopSession(msg.reason || "Session full", "err");
            }
          }
        } catch {}
        return;
      }

      if (event.data instanceof ArrayBuffer) {
        handleBinaryFrame(event.data);
      }
    };

    socket.onerror = () => {
      stopSession("Network error — try a phone hotspot", "err");
    };

    socket.onclose = () => {
      if (isListening) {
        stopSession("Disconnected from host", "warn");
      }
    };
  }

  volumeSlider.addEventListener("input", updateGain);
  listenBtn.addEventListener("click", () => {
    if (isListening) {
      stopSession("Stopped", "");
    } else {
      startSession();
    }
  });

  loadHostInfo();
})();
