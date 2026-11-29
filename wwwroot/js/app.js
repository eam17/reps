// Small browser helpers called from Blazor via IJSRuntime (see Services/DeviceService.cs)
(function () {
    let ctx = null;
    let lock = null;
    let wantLock = false;

    function audio() {
        const C = window.AudioContext || window.webkitAudioContext;
        if (!C) return null;
        if (!ctx) ctx = new C();
        if (ctx.state === 'suspended') ctx.resume();
        return ctx;
    }

    function tone(freq, start, dur, type, vol) {
        const c = audio();
        if (!c) return;
        const o = c.createOscillator();
        const g = c.createGain();
        o.type = type || 'square';
        o.frequency.value = freq;
        const t0 = c.currentTime + start;
        g.gain.setValueAtTime(0.0001, t0);
        g.gain.exponentialRampToValueAtTime(vol || 0.07, t0 + 0.02);
        g.gain.exponentialRampToValueAtTime(0.0001, t0 + dur);
        o.connect(g);
        g.connect(c.destination);
        o.start(t0);
        o.stop(t0 + dur + 0.05);
    }

    async function acquire() {
        try {
            if ('wakeLock' in navigator && !lock && document.visibilityState === 'visible') {
                lock = await navigator.wakeLock.request('screen');
                lock.addEventListener('release', () => { lock = null; });
            }
        } catch (e) { /* not supported or denied */ }
    }

    document.addEventListener('visibilitychange', () => {
        if (wantLock && document.visibilityState === 'visible') acquire();
    });

    window.repcity = {
        vibrate(ms) {
            try { if (navigator.vibrate) navigator.vibrate(ms); } catch (e) { }
        },
        // iOS only allows audio after a user gesture, so this is called on taps
        unlockAudio() {
            try { audio(); } catch (e) { }
        },
        beep() {
            try { tone(880, 0, 0.15, 'square', 0.05); } catch (e) { }
        },
        restDone(sound) {
            try { if (navigator.vibrate) navigator.vibrate([120, 80, 120]); } catch (e) { }
            if (!sound) return;
            try { tone(660, 0, 0.12); tone(990, 0.16, 0.22); } catch (e) { }
        },
        jingle() {
            try {
                [523.25, 659.25, 783.99, 1046.5].forEach((f, i) => tone(f, i * 0.12, 0.18, 'square', 0.06));
                tone(1046.5, 0.52, 0.6, 'triangle', 0.09);
                tone(783.99, 0.52, 0.6, 'triangle', 0.05);
            } catch (e) { }
        },
        async wakeLock(on) {
            wantLock = on;
            try {
                if (on) await acquire();
                else if (lock) { await lock.release(); lock = null; }
            } catch (e) { }
        },
        // tick for the last seconds of a ride segment
        countdown() {
            try { tone(660, 0, 0.09, 'square', 0.05); } catch (e) { }
        },
        // new ride segment starts
        go(sound) {
            try { if (navigator.vibrate) navigator.vibrate([60, 40, 160]); } catch (e) { }
            if (!sound) return;
            try { tone(880, 0, 0.12); tone(1175, 0.13, 0.25); } catch (e) { }
        },
        async shareFile(name, text, mime) {
            const type = mime || 'application/json';
            try {
                const file = new File([text], name, { type });
                if (navigator.canShare && navigator.canShare({ files: [file] })) {
                    await navigator.share({ files: [file], title: name });
                    return 'shared';
                }
            } catch (e) {
                if (e && e.name === 'AbortError') return 'cancelled';
            }
            window.repcity.download(name, text, type);
            return 'downloaded';
        },
        download(name, text, mime) {
            const blob = new Blob([text], { type: mime || 'application/json' });
            const url = URL.createObjectURL(blob);
            const a = document.createElement('a');
            a.href = url;
            a.download = name;
            document.body.appendChild(a);
            a.click();
            a.remove();
            setTimeout(() => URL.revokeObjectURL(url), 2000);
        }
    };
})();
