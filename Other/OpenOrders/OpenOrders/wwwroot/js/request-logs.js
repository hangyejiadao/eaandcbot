// 为请求日志提供完整信息复制功能，并兼容不支持异步剪贴板 API 的浏览器。
(function () {
    async function copyText(text) {
        if (window.isSecureContext && navigator.clipboard?.writeText) {
            try {
                await navigator.clipboard.writeText(text);
                return;
            } catch {
                // 剪贴板权限不可用时，继续使用浏览器兼容复制方式。
            }
        }
        const activeElement = document.activeElement;
        const input = document.createElement('textarea');
        input.value = text;
        input.readOnly = true;
        input.tabIndex = -1;
        input.setAttribute('aria-hidden', 'true');
        input.style.position = 'fixed';
        input.style.left = '-9999px';
        input.style.top = '0';
        document.body.append(input);
        try {
            input.select();
            if (!document.execCommand('copy')) {
                throw new Error('复制失败');
            }
        } finally {
            input.remove();
            if (activeElement?.isConnected && !activeElement.disabled) {
                activeElement.focus({ preventScroll: true });
            }
        }
    }

    document.querySelectorAll('[data-copy-request-log]').forEach(button => {
        button.addEventListener('click', async () => {
            const target = document.getElementById(button.dataset.copyTarget || '');
            const status = button.parentElement?.querySelector('[data-copy-status]');
            if (!target) {
                if (status) {
                    status.className = 'small text-danger';
                    status.textContent = '复制失败';
                }
                return;
            }
            const restoreFocus = document.activeElement === button;
            button.disabled = true;
            if (status) {
                status.className = 'small text-muted';
                status.textContent = '';
            }
            try {
                await copyText(target.textContent || '');
                if (status) {
                    status.className = 'small text-success';
                    status.textContent = '已复制';
                }
            } catch {
                if (status) {
                    status.className = 'small text-danger';
                    status.textContent = '复制失败，请手动复制';
                }
            } finally {
                button.disabled = false;
                if (restoreFocus && button.isConnected) {
                    button.focus({ preventScroll: true });
                }
            }
        });
    });
})();
