window.lynxServe = {
    enterFullscreen: function () {
        const element = document.documentElement;
        if (element.requestFullscreen) {
            element.requestFullscreen().catch(() => { });
        } else if (element.webkitRequestFullscreen) {
            element.webkitRequestFullscreen();
        }
    },
    getSessionValue: function (key) {
        return sessionStorage.getItem(key);
    },
    setSessionValue: function (key, value) {
        sessionStorage.setItem(key, value);
    },
    getLocalValue: function (key) {
        return localStorage.getItem(key);
    },
    setLocalValue: function (key, value) {
        localStorage.setItem(key, value);
    },
    downloadTextFile: function (fileName, content) {
        const blob = new Blob([content], { type: 'text/csv;charset=utf-8' });
        const link = document.createElement('a');
        link.href = URL.createObjectURL(blob);
        link.download = fileName;
        link.click();
        URL.revokeObjectURL(link.href);
    },
    printHtml: function (html) {
        const win = window.open('', '_blank', 'width=800,height=600');
        if (!win) return;
        win.document.write(html);
        win.document.close();
        win.focus();
        win.print();
    },
    hashPin: async function (pin) {
        const data = new TextEncoder().encode(pin);
        const hash = await crypto.subtle.digest('SHA-256', data);
        return Array.from(new Uint8Array(hash), byte => byte.toString(16).padStart(2, '0')).join('');
    },
    reload: function () {
        window.location.reload();
    },
    scrollToElement: function (id, block) {
        document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: block || 'start' });
    },
    setBackgroundColor: function (color) {
        const root = document.documentElement.style;
        let hex = (color || '').trim();
        let r = 255, g = 255, b = 255, valid = false;
        let h = hex.charAt(0) === '#' ? hex.slice(1) : hex;
        if (h.length === 3) {
            h = h.split('').map(c => c + c).join('');
        }
        if (/^[0-9a-fA-F]{6}$/.test(h)) {
            r = parseInt(h.slice(0, 2), 16);
            g = parseInt(h.slice(2, 4), 16);
            b = parseInt(h.slice(4, 6), 16);
            valid = true;
        }
        const useColor = valid ? '#' + h : '#f4f3f0';
        const luminance = valid ? (0.299 * r + 0.587 * g + 0.114 * b) / 255 : 1;
        const fg = luminance > 0.6 ? '#212529' : '#ffffff';
        const ring = luminance > 0.6 ? 'rgba(33, 37, 41, 0.4)' : 'rgba(255, 255, 255, 0.55)';
        root.setProperty('--user-bg', useColor);
        root.setProperty('--user-fg', fg);
        root.setProperty('--user-ring', ring);
        document.body.style.backgroundColor = useColor;
        document.body.style.color = fg;
    },
    setUserColorVariable: function (color) {
        const root = document.documentElement.style;
        let hex = (color || '').trim();
        let h = hex.charAt(0) === '#' ? hex.slice(1) : hex;
        if (h.length === 3) {
            h = h.split('').map(c => c + c).join('');
        }
        if (/^[0-9a-fA-F]{6}$/.test(h)) {
            const r = parseInt(h.slice(0, 2), 16);
            const g = parseInt(h.slice(2, 4), 16);
            const b = parseInt(h.slice(4, 6), 16);
            const luminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255;
            const fg = luminance > 0.6 ? '#212529' : '#ffffff';
            const ring = luminance > 0.6 ? 'rgba(33, 37, 41, 0.4)' : 'rgba(255, 255, 255, 0.55)';
            root.setProperty('--user-bg', '#' + h);
            root.setProperty('--user-fg', fg);
            root.setProperty('--user-ring', ring);
        }
    },
    setBodyBackgroundColor: function (color) {
        const root = document.documentElement.style;
        let hex = (color || '').trim();
        let h = hex.charAt(0) === '#' ? hex.slice(1) : hex;
        if (h.length === 3) {
            h = h.split('').map(c => c + c).join('');
        }
        if (/^[0-9a-fA-F]{6}$/.test(h)) {
            root.setProperty('--user-bg', '#' + h);
            document.body.style.backgroundColor = '#' + h;
        } else {
            root.setProperty('--user-bg', '#f8f9fa');
            document.body.style.backgroundColor = '#f8f9fa';
        }
    },
    setCompanyColor: function (color) {
        const root = document.documentElement.style;
        let hex = (color || '').trim();
        let h = hex.charAt(0) === '#' ? hex.slice(1) : hex;
        if (h.length === 3) {
            h = h.split('').map(c => c + c).join('');
        }
        if (/^[0-9a-fA-F]{6}$/.test(h)) {
            const r = parseInt(h.slice(0, 2), 16);
            const g = parseInt(h.slice(2, 4), 16);
            const b = parseInt(h.slice(4, 6), 16);
            root.setProperty('--company-color', '#' + h);
            root.setProperty('--company-color-rgb', `${r}, ${g}, ${b}`);
        } else {
            root.setProperty('--company-color', '#0d6efd');
            root.setProperty('--company-color-rgb', '13, 110, 253');
        }
    },
    setPointerCapture: function (element, pointerId) {
        element.setPointerCapture?.(pointerId);
    },
    releasePointerCapture: function (element, pointerId) {
        element.releasePointerCapture?.(pointerId);
    },
    getBoundingClientRect: function (element) {
        const rect = element.getBoundingClientRect();
        return { left: rect.left, top: rect.top, width: rect.width, height: rect.height };
    },
    notifyNewOrder: function () {
        try {
            const context = new (window.AudioContext || window.webkitAudioContext)();
            const oscillator = context.createOscillator();
            const gain = context.createGain();
            oscillator.frequency.value = 880;
            gain.gain.value = 0.08;
            oscillator.connect(gain).connect(context.destination);
            oscillator.start();
            oscillator.stop(context.currentTime + 0.25);
        } catch { }
    },
    notifyOrderReady: function () {
        try {
            const context = new (window.AudioContext || window.webkitAudioContext)();
            const oscillator = context.createOscillator();
            const gain = context.createGain();
            oscillator.frequency.value = 1200;
            gain.gain.value = 0.1;
            oscillator.connect(gain).connect(context.destination);
            oscillator.start();
            oscillator.stop(context.currentTime + 0.4);
            // Zweiter Ton für Unterscheidung
            setTimeout(() => {
                const osc2 = context.createOscillator();
                const gain2 = context.createGain();
                osc2.frequency.value = 1400;
                gain2.gain.value = 0.1;
                osc2.connect(gain2).connect(context.destination);
                osc2.start();
                osc2.stop(context.currentTime + 0.3);
            }, 200);
        } catch { }
    },
    startCanvasDrag: function (dotNetObj) {
        const moveHandler = (e) => {
            dotNetObj.invokeMethodAsync('OnJsDragMove', e.clientX, e.clientY).catch(err => console.error('OnJsDragMove error:', err));
        };

        const upHandler = (e) => {
            document.removeEventListener('mousemove', moveHandler);
            document.removeEventListener('mouseup', upHandler);
            dotNetObj.invokeMethodAsync('OnJsDragUp', e.clientX, e.clientY).catch(err => console.error('OnJsDragUp error:', err));
        };

        document.addEventListener('mousemove', moveHandler);
        document.addEventListener('mouseup', upHandler);
    }
};
