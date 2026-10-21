(() => {
    const section = document.querySelector('[data-screenshots-url]');
    if (!section) return;

    const gallery = section.querySelector('.trade-screenshot-gallery');
    let timer;

    function observeImage(figure) {
        const image = figure.querySelector('img');
        const error = figure.querySelector('[data-image-error]');
        if (!image || !error) return;
        function showError() {
            image.hidden = true;
            error.hidden = false;
        }
        image.addEventListener('error', showError, { once: true });
        if (image.complete && image.naturalWidth === 0) showError();
    }

    function renderUploaded(figure, screenshot) {
        const url = new URL(screenshot.url);
        if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password) return;

        figure.dataset.url = url.href;
        figure.replaceChildren();
        const caption = document.createElement('figcaption');
        const heading = document.createElement('h3');
        heading.className = 'h6 mb-0';
        heading.textContent = `${section.dataset.symbol} · ${screenshot.timeframe}`;
        const original = document.createElement('a');
        original.href = url.href;
        original.target = '_blank';
        original.rel = 'noopener noreferrer';
        original.textContent = '查看原图';
        caption.append(heading, original);

        const link = original.cloneNode();
        link.setAttribute('aria-label', `查看 ${screenshot.timeframe} 原图`);
        const image = document.createElement('img');
        image.alt = `${section.dataset.symbol} ${screenshot.timeframe} 交易截图`;
        image.width = 1280;
        image.height = 720;
        image.loading = 'lazy';
        image.decoding = 'async';
        image.src = url.href;
        link.append(image);
        const error = document.createElement('p');
        error.className = 'text-muted mt-2';
        error.dataset.imageError = '';
        error.hidden = true;
        error.textContent = '图片加载失败，请稍后重试或查看原图。';
        figure.append(caption, link, error);
        observeImage(figure);
    }

    function hasPending() {
        return Array.from(gallery.querySelectorAll('[data-timeframe]')).some(figure => !figure.dataset.url);
    }

    async function refresh() {
        if (document.hidden || !hasPending()) return;
        try {
            const response = await fetch(section.dataset.screenshotsUrl, {
                headers: { Accept: 'application/json' },
                cache: 'no-store',
                signal: AbortSignal.timeout(15000)
            });
            if (response.status === 401 || response.status === 404 || response.redirected) return;
            if (!response.ok) throw new Error('截图状态暂不可用');
            const screenshots = await response.json();
            for (const screenshot of screenshots) {
                const figure = Array.from(gallery.children).find(item => item.dataset.timeframe === screenshot.timeframe);
                if (figure && screenshot.url && screenshot.url !== figure.dataset.url) renderUploaded(figure, screenshot);
            }
        } catch {
            // 临时网络故障保留已有图片，下次轮询继续。
        }
        if (hasPending()) timer = window.setTimeout(refresh, 10000);
    }

    gallery.querySelectorAll('figure').forEach(observeImage);
    if (hasPending()) timer = window.setTimeout(refresh, 5000);
    document.addEventListener('visibilitychange', () => {
        window.clearTimeout(timer);
        if (!document.hidden && hasPending()) timer = window.setTimeout(refresh, 0);
    });
    window.addEventListener('pagehide', () => window.clearTimeout(timer));
})();
