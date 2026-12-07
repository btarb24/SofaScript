// Browser-side helpers for SofaScript. Chart geometry is computed in C#; this file only
// reports the viewport, forwards keys, keeps the screen awake and draws color plates.
window.sofa = (() => {
    let wakeLock = null;

    async function keepAwake() {
        try {
            if ('wakeLock' in navigator && document.visibilityState === 'visible') {
                wakeLock = await navigator.wakeLock.request('screen');
            }
        } catch {
            // Not fatal: the WPF host also keeps the display on.
        }
    }

    function initDisplay(dotnet) {
        const report = () => dotnet.invokeMethodAsync('OnViewport',
            window.innerWidth, window.innerHeight, screen.width, screen.height, window.devicePixelRatio || 1);
        window.addEventListener('resize', report);
        report();

        const keys = new Set(['ArrowUp', 'ArrowDown', 'r', 'R', 'Escape']);
        document.addEventListener('keydown', e => {
            if (keys.has(e.key) && !(e.target instanceof HTMLInputElement)) {
                e.preventDefault();
                dotnet.invokeMethodAsync('OnKey', e.key);
            }
        });

        keepAwake();
        document.addEventListener('visibilitychange', keepAwake);
    }

    function close() {
        if (window.chrome && window.chrome.webview) {
            window.chrome.webview.postMessage('close');
        } else {
            window.close();
        }
    }

    // Small deterministic PRNG so a plate looks the same every time it's redrawn.
    function mulberry32(seed) {
        return () => {
            seed |= 0; seed = (seed + 0x6D2B79F5) | 0;
            let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
            t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
            return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
        };
    }

    function jitter(hex, factor) {
        const n = parseInt(hex.slice(1), 16);
        const c = [(n >> 16) & 255, (n >> 8) & 255, n & 255].map(v => Math.max(0, Math.min(255, Math.round(v * factor))));
        return `rgb(${c[0]},${c[1]},${c[2]})`;
    }

    // Seven-segment digits (same table as ColorPlates.SegmentDigits in C#).
    const segmentDigits = {
        0: 'abcdef', 1: 'bc', 2: 'abdeg', 3: 'abcdg', 4: 'bcfg',
        5: 'acdfg', 6: 'acdefg', 7: 'abc', 8: 'abcdefg', 9: 'abcdfg',
    };

    // Draws digits as thick rounded segments, centred in a square canvas of the given size.
    function drawSegments(ctx, text, size) {
        const w = size * 0.2, h = w * 2, gap = w * 0.75;
        const total = text.length * w + (text.length - 1) * gap;
        const top = (size - h) / 2;
        ctx.lineWidth = w * 0.3;
        ctx.lineCap = 'round';
        ctx.strokeStyle = '#000';
        [...text].forEach((digit, i) => {
            const x = (size - total) / 2 + i * (w + gap);
            const p = {
                tl: [x, top], tr: [x + w, top], ml: [x, top + h / 2],
                mr: [x + w, top + h / 2], bl: [x, top + h], br: [x + w, top + h],
            };
            const ends = { a: ['tl', 'tr'], b: ['tr', 'mr'], c: ['mr', 'br'], d: ['bl', 'br'], e: ['ml', 'bl'], f: ['tl', 'ml'], g: ['ml', 'mr'] };
            for (const seg of segmentDigits[digit] || '') {
                const [from, to] = ends[seg];
                ctx.beginPath();
                ctx.moveTo(...p[from]);
                ctx.lineTo(...p[to]);
                ctx.stroke();
            }
        });
    }

    function makeMask(size, draw) {
        const canvas = document.createElement('canvas');
        canvas.width = canvas.height = size;
        const ctx = canvas.getContext('2d');
        draw(ctx);
        const data = ctx.getImageData(0, 0, size, size).data;
        return (x, y) => data[(Math.floor(y) * size + Math.floor(x)) * 4 + 3] > 128;
    }

    // Plate colours are computed in C# (ColorPlates) so they sit on a confusion line. Transformation plates
    // draw the normal number in segments; the strokes it shares with the deficient number use `shared`.
    function drawPlate(id, plate) {
        const canvas = document.getElementById(id);
        if (!canvas) return;
        const key = JSON.stringify(plate) + canvas.width;
        if (canvas.dataset.key === key) return;
        canvas.dataset.key = key;

        const size = canvas.width;
        const ctx = canvas.getContext('2d');
        ctx.clearRect(0, 0, size, size);

        let inFigure, inShared = () => false;
        if (plate.segments) {
            inFigure = makeMask(size, c => drawSegments(c, plate.normal, size));
            inShared = makeMask(size, c => drawSegments(c, plate.deficient, size));
        } else {
            inFigure = makeMask(size, c => {
                c.fillStyle = '#000';
                c.textAlign = 'center';
                c.textBaseline = 'middle';
                c.font = `bold ${Math.round(size * 0.55)}px Arial, sans-serif`;
                c.fillText(plate.normal, size / 2, size * 0.52);
            });
        }

        const seed = plate.seed;
        const rnd = mulberry32(seed);
        const radius = size / 2 * 0.97;
        const rMin = size * 0.006, rMax = size * 0.018, spacing = size * 0.002;
        const cell = rMax * 2 + spacing;
        const cols = Math.ceil(size / cell);
        const grid = new Map();
        let placed = 0;

        for (let attempt = 0; attempt < 60000 && placed < 5000; attempt++) {
            const r = rMin + (rMax - rMin) * Math.pow(rnd(), 1.6);
            const x = rnd() * size, y = rnd() * size;
            if (Math.hypot(x - size / 2, y - size / 2) + r > radius) continue;

            const gx = Math.floor(x / cell), gy = Math.floor(y / cell);
            let clear = true;
            for (let dx = -1; dx <= 1 && clear; dx++) {
                for (let dy = -1; dy <= 1 && clear; dy++) {
                    const list = grid.get((gy + dy) * cols + (gx + dx));
                    if (!list) continue;
                    for (const d of list) {
                        if (Math.hypot(d.x - x, d.y - y) < d.r + r + spacing) { clear = false; break; }
                    }
                }
            }
            if (!clear) continue;

            const k = gy * cols + gx;
            if (!grid.has(k)) grid.set(k, []);
            grid.get(k).push({ x, y, r });
            placed++;

            const set = inShared(x, y) ? plate.shared : inFigure(x, y) ? plate.figure : plate.background;
            ctx.fillStyle = jitter(set[Math.floor(rnd() * set.length)], 0.9 + rnd() * 0.2);
            ctx.beginPath();
            ctx.arc(x, y, r, 0, Math.PI * 2);
            ctx.fill();
        }
    }

    // Randomize received: a short, soft-edged 1 kHz sine, like a clinical monitor's beep. The fades in and out keep
    // it from clicking. One audio context is reused; WebView2 is started with autoplay allowed, so no tap is needed.
    let audio = null;

    function beep() {
        const Ctx = window.AudioContext || window.webkitAudioContext;
        if (!Ctx) {
            return;
        }

        audio = audio || new Ctx();
        if (audio.state === 'suspended') {
            audio.resume();
        }

        const t = audio.currentTime + 0.01;
        const tone = audio.createOscillator();
        const level = audio.createGain();
        tone.type = 'sine';
        tone.frequency.value = 1000;
        level.gain.setValueAtTime(0, t);
        level.gain.linearRampToValueAtTime(0.3, t + 0.006);
        level.gain.setValueAtTime(0.3, t + 0.11);
        level.gain.exponentialRampToValueAtTime(0.0001, t + 0.16);
        tone.connect(level).connect(audio.destination);
        tone.start(t);
        tone.stop(t + 0.17);
    }

    // Phone "Disconnected" screen: no reconnect overlay or retries while idle (see App.razor).
    function setIdle(idle) {
        document.body.classList.toggle('sofa-idle', idle);
    }

    function isIdle() {
        return document.body.classList.contains('sofa-idle');
    }

    // Reconnect button: plain JavaScript, because the Blazor connection may already be gone (app closed or
    // restarted). Reloading starts a fresh connection, which rejoins the laptop.
    // Rx steps panel: reopens where it was left. The position is kept on the phone (localStorage), so it also
    // survives a reconnect or a reload of the page.
    function restoreRxScroll(id) {
        const panel = document.getElementById(id);
        if (!panel || panel.dataset.restored) {
            return;
        }

        panel.dataset.restored = '1';
        panel.scrollTop = Number(localStorage.getItem('sofa.rxScroll')) || 0;
        panel.addEventListener('scroll', () => localStorage.setItem('sofa.rxScroll', String(Math.round(panel.scrollTop))), { passive: true });
    }

    async function reconnect() {
        const message = document.getElementById('reconnect-message');
        try {
            const response = await fetch(location.href, { cache: 'no-store' });
            if (response.ok) {
                location.reload();
                return;
            }
        } catch {
            // Fall through to the message.
        }

        if (message) {
            message.textContent = "Can't reach the laptop. Make sure SofaScript is running, then try again.";
        }
    }

    return { initDisplay, close, drawPlate, beep, setIdle, isIdle, restoreRxScroll, reconnect };
})();
