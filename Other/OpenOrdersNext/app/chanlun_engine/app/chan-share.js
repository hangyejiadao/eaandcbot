(function () {
  'use strict';
  const qrFactory = typeof module !== 'undefined' && module.exports ? require('../vendor/ui/qrcode/qrcode.js') : null;
  const C=typeof module!=='undefined'&&module.exports?require('./core.js'):window.ChanCore;
  const FONT = 'system-ui, -apple-system, BlinkMacSystemFont, "PingFang SC", "Microsoft YaHei", sans-serif';
  let ui = null, generation = 0;
  function text(value, label, max, fallback) {
    if (value === undefined || value === null || value === '') return fallback;
    if (typeof value !== 'string' || Array.from(value).length > max || /[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f]/.test(value)) throw new Error(label + '须为最多' + max + '字的文本。');
    return value.replace(/\r\n?/g, '\n').trim() || fallback;
  }
  function parameters(input) {
    if (!input || typeof input !== 'object' || Array.isArray(input)) throw new Error('请提供当前图表和观察信息。');
    if (typeof input.chartDataUrl !== 'string' || input.chartDataUrl.length > 64 * 1024 * 1024 || !/^data:image\/png;base64,iVBORw0KGgo[A-Za-z0-9+/]*={0,2}$/.test(input.chartDataUrl)) throw new Error('请使用当前图表生成的本地PNG图片。');
    let url;
    try { url = new URL(input.url); } catch { throw new Error('二维码网址须为完整的HTTP或HTTPS网站入口。'); }
    if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password || url.search || url.hash || url.href.length > 512) throw new Error('二维码网址须为不含登录信息、查询参数或片段的HTTP或HTTPS网站入口，最长512字符。');
    return {
      chartDataUrl: input.chartDataUrl, url: url.href,
      title: text(input.title, '标题', 80, '缠论分析图'),
      symbol: text(input.symbol, '代码', 48, '未提供'),
      period: text(input.period, '周期', 24, '未提供'),
      asOf: text(input.asOf, '观察时点', 80, '未提供'),
      sourceLabel: text(input.sourceLabel, '数据来源', 200, '来源未说明；是否示例未知'),
      summaryText: text(input.summaryText, '当前结构描述', 400, '当前结构描述未提供。')
    };
  }
  function imageFrom(dataUrl) {
    return new Promise((resolve, reject) => {
      const image = new Image(), timer = setTimeout(() => reject(new Error('图表图片读取超时，请重试。')), 10000);
      image.onload = () => { clearTimeout(timer); resolve(image); };
      image.onerror = () => { clearTimeout(timer); reject(new Error('图表PNG无法读取，请重新生成图表后重试。')); };
      image.decoding = 'async'; image.src = dataUrl;
    });
  }
  function wrap(context, value, width) {
    const lines = [];
    for (const paragraph of value.split('\n')) {
      let line = '';
      for (const character of Array.from(paragraph)) {
        if (line && context.measureText(line + character).width > width) { lines.push(line.trimEnd()); line = character.trimStart(); }
        else line += character;
      }
      lines.push(line);
    }
    return lines;
  }
  function drawCard(image, value) {
    const factory = qrFactory || (typeof window !== 'undefined' && window.qrcode);
    if (typeof factory !== 'function') throw new Error('本地二维码组件未加载，请刷新页面后重试。');
    let qr;
    try { qr = factory(0, 'M'); qr.addData(value.url, 'Byte'); qr.make(); }
    catch { throw new Error('二维码生成失败，请使用更短的网站入口网址。'); }
    if (!image.naturalWidth || !image.naturalHeight) throw new Error('图表图片没有有效尺寸，请重新生成。');
    const width = Math.ceil(Math.max(1200, image.naturalWidth / 0.92)), unit = width / 1200, padding = Math.round(48 * unit), contentWidth = width - 2 * padding;
    const canvas = document.createElement('canvas'), context = canvas.getContext('2d');
    if (!context) throw new Error('浏览器无法绘制图片，请重新打开页面后重试。');
    const blocks = [], font = (size, weight) => (weight || 400) + ' ' + (size * unit) + 'px ' + FONT;
    let y = padding;
    const block = (content, size, lineHeight, gap, weight, colour, available = contentWidth) => {
      context.font = font(size, weight);
      const lines = wrap(context, content, available);
      blocks.push({lines, x: padding, y, font: font(size, weight), lineHeight: lineHeight * unit, colour: colour || '#171717'});
      y += lines.length * lineHeight * unit + gap * unit;
    };
    block(value.title, 36, 49, 12, 600);
    block('代码：' + value.symbol + '    周期：' + value.period, 25, 37, 5);
    block('截至：' + C.formatTime(value.asOf,{empty:value.asOf}), 23, 35, 5, 400, '#444444');
    block('数据来源：' + value.sourceLabel, 23, 35, 24, 400, '#444444');
    const chartY = Math.ceil(y), chartHeight = Math.ceil(contentWidth * image.naturalHeight / image.naturalWidth);
    y = chartY + chartHeight + 22 * unit;
    block('图表：TradingView Lightweight Charts · tradingview.com', 20, 31, 25, 400, '#444444');
    const modules = qr.getModuleCount(), cell = Math.max(4, Math.floor(260 * unit / (modules + 8))), qrSize = (modules + 8) * cell;
    const qrX = width - padding - qrSize, qrY = Math.ceil(y), footerStart = y;
    const summaryWidth = contentWidth - qrSize - 36 * unit;
    block('当前结构', 25, 37, 8, 600, '#171717', summaryWidth);
    block(value.summaryText, 25, 39, 0, 400, '#171717', summaryWidth);
    const qrCaptionHeight = 38 * unit;
    y = Math.max(y, footerStart + qrSize + qrCaptionHeight) + 26 * unit;
    block('网站入口：' + value.url, 20, 31, 0, 400, '#444444');
    const height = Math.ceil(y + padding);
    if (width > 16384 || height > 16384 || width * height > 16777216) throw new Error('分析图尺寸过大，请缩小图表范围后重试。');
    canvas.width = width; canvas.height = height;
    context.fillStyle = '#ffffff'; context.fillRect(0, 0, width, height); context.textBaseline = 'top';
    for (const item of blocks) {
      context.font = item.font; context.fillStyle = item.colour;
      item.lines.forEach((line, index) => context.fillText(line, item.x, item.y + index * item.lineHeight));
    }
    // Use the full source rectangle, including its original attribution. Never crop.
    context.imageSmoothingEnabled = true; context.drawImage(image, padding, chartY, contentWidth, chartHeight);
    context.imageSmoothingEnabled = false; context.fillStyle = '#ffffff'; context.fillRect(qrX, qrY, qrSize, qrSize); context.fillStyle = '#000000';
    for (let row = 0; row < modules; row++) for (let column = 0; column < modules; column++) if (qr.isDark(row, column)) context.fillRect(qrX + (column + 4) * cell, qrY + (row + 4) * cell, cell, cell);
    context.font = font(21); context.textAlign = 'center'; context.fillStyle = '#171717';
    context.fillText('扫码打开网站', qrX + qrSize / 2, qrY + qrSize + 10 * unit);
    const dataUrl = canvas.toDataURL('image/png');
    if (!dataUrl.startsWith('data:image/png;base64,')) throw new Error('图片导出失败，请缩小图表范围后重试。');
    return {dataUrl, width, height};
  }
  function pngFile(dataUrl, name) {
    try {
      if (typeof File !== 'function') return null;
      const binary = atob(dataUrl.slice(dataUrl.indexOf(',') + 1)), bytes = Uint8Array.from(binary, character => character.charCodeAt(0));
      return new File([bytes], name, {type: 'image/png'});
    } catch { return null; }
  }
  function canShare(file) {
    try { return !!file && typeof navigator !== 'undefined' && typeof navigator.share === 'function' && typeof navigator.canShare === 'function' && navigator.canShare({files: [file]}); }
    catch { return false; }
  }
  function ensureDialog() {
    if (ui) return ui;
    if (typeof document === 'undefined' || !document.body) throw new Error('浏览器页面尚未就绪，请稍后重试。');
    const style = document.createElement('style'); style.id = 'chanShareStyle';
    style.textContent = '.chan-share-dialog{width:min(980px,calc(100vw - 24px));max-width:calc(100vw - 24px);max-height:calc(100dvh - 24px);padding:0;border:1px solid var(--line,#35435c);border-radius:9px;background:var(--panel,#171e2b);color:var(--text,#e2e8f0);font:15px/1.6 ' + FONT + ';overflow:auto}.chan-share-dialog::backdrop{background:#050912a6}.chan-share-heading{display:flex;align-items:center;justify-content:space-between;gap:16px;padding:16px 20px}.chan-share-heading h2{margin:0;font-size:18px;font-weight:600}.chan-share-close{font:inherit;font-size:24px;line-height:1;border:0;background:transparent;color:inherit;min-width:42px;min-height:42px;cursor:pointer}.chan-share-status{margin:0;padding:0 20px 14px;font-size:14px;overflow-wrap:anywhere}.chan-share-view{overflow:auto;max-height:65dvh;margin:0 20px;border:1px solid var(--line,#35435c);background:#fff;touch-action:pan-x pan-y pinch-zoom}.chan-share-zoom{display:block;width:100%;padding:0;margin:0;border:0;background:#fff;cursor:zoom-in}.chan-share-zoom img{display:block;width:100%;height:auto}.chan-share-view.is-actual-size .chan-share-zoom{width:max-content;cursor:zoom-out}.chan-share-view.is-actual-size img{width:auto;max-width:none}.chan-share-help{padding:10px 20px 0;margin:0;font-size:13px;color:var(--muted,#a4b1c5)}.chan-share-actions{display:flex;align-items:center;justify-content:flex-end;flex-wrap:wrap;gap:10px;padding:16px 20px}.chan-share-actions .button{display:inline-flex;align-items:center;justify-content:center;min-height:42px;padding:8px 15px;font:inherit;text-decoration:none;border:1px solid var(--line,#526176);border-radius:5px;background:var(--bg,#101622);color:var(--text,#e2e8f0);cursor:pointer}.chan-share-actions .button:disabled{opacity:.55;cursor:wait}.chan-share-dialog :focus-visible{outline:2px solid var(--accent,#8db8fb);outline-offset:3px}.chan-share-dialog [hidden]{display:none!important}@media(max-width:600px){.chan-share-heading{padding:12px 14px}.chan-share-status{padding:0 14px 12px}.chan-share-view{margin:0 14px;max-height:62dvh}.chan-share-help{padding:10px 14px 0}.chan-share-actions{padding:14px;justify-content:stretch}.chan-share-actions .button{flex:1}}';
    const dialog = document.createElement('dialog'); dialog.id = 'chanShareDialog'; dialog.className = 'chan-share-dialog'; dialog.setAttribute('aria-labelledby', 'chanShareTitle');
    if (typeof dialog.showModal !== 'function') throw new Error('此浏览器不支持图片预览对话框，请使用更新的浏览器。');
    const heading = document.createElement('div'); heading.className = 'chan-share-heading';
    const title = document.createElement('h2'); title.id = 'chanShareTitle'; title.textContent = '分享分析图';
    const close = document.createElement('button'); close.id = 'chanShareClose'; close.type = 'button'; close.className = 'chan-share-close'; close.textContent = '×'; close.setAttribute('aria-label', '关闭分享预览'); close.autofocus = true;
    const status = document.createElement('p'); status.id = 'chanShareStatus'; status.className = 'chan-share-status'; status.setAttribute('role', 'status'); status.setAttribute('aria-live', 'polite');
    const view = document.createElement('div'); view.className = 'chan-share-view'; view.hidden = true;
    const zoom = document.createElement('button'); zoom.id = 'chanShareZoom'; zoom.type = 'button'; zoom.className = 'chan-share-zoom'; zoom.setAttribute('aria-label', '切换分析图原尺寸显示'); zoom.setAttribute('aria-pressed', 'false');
    const image = document.createElement('img'); image.id = 'chanShareImage';
    const help = document.createElement('p'); help.className = 'chan-share-help'; help.hidden = true;
    const actions = document.createElement('div'); actions.className = 'chan-share-actions';
    const download = document.createElement('a'); download.id = 'chanShareDownload'; download.className = 'button'; download.textContent = '下载图片'; download.hidden = true;
    const share = document.createElement('button'); share.id = 'chanShareSystem'; share.type = 'button'; share.className = 'button'; share.textContent = '系统分享'; share.hidden = true;
    heading.append(title, close); zoom.append(image); view.append(zoom); actions.append(download, share); dialog.append(heading, status, view, help, actions); document.head.append(style); document.body.append(dialog);
    ui = {dialog, status, view, zoom, image, help, download, share, file: null, title: '', previousFocus: null};
    close.addEventListener('click', () => dialog.close());
    dialog.addEventListener('close', () => { if (ui.previousFocus?.isConnected) ui.previousFocus.focus({preventScroll: true}); });
    zoom.addEventListener('click', () => { const actual = view.classList.toggle('is-actual-size'); zoom.setAttribute('aria-pressed', String(actual)); });
    share.addEventListener('click', async () => {
      if (!ui.file || !canShare(ui.file)) { status.textContent = '此浏览器不支持图片分享，请下载图片。'; return; }
      share.disabled = true;
      try { await navigator.share({files: [ui.file], title: ui.title}); status.textContent = '已交给系统分享；发送结果请以系统中的操作为准。'; }
      catch (error) { status.textContent = error?.name === 'AbortError' ? '已取消系统分享，仍可下载图片。' : '系统分享未完成，请下载图片后重试。'; }
      finally { share.disabled = false; }
    });
    return ui;
  }
  async function preview(input) {
    const request = ++generation, target = ensureDialog();
    target.file = null; target.download.hidden = true; target.share.hidden = true; target.view.hidden = true; target.help.hidden = true;
    target.status.setAttribute('role', 'status'); target.status.textContent = '正在本地生成分析图…';
    if (!target.dialog.open) { target.previousFocus = document.activeElement; target.dialog.showModal(); }
    try {
      const value = parameters(input);
      const [image] = await Promise.all([imageFrom(value.chartDataUrl),
        typeof window === 'undefined' ? null : window.ChanDeferredAssets?.qr()]);
      if (request !== generation) throw new Error('已有新的分享预览，本次生成已取消。');
      const card = drawCard(image, value), name = 'chanlun-' + value.symbol.replace(/[^\w\u4e00-\u9fff-]/g, '_').slice(0, 48) + '-analysis.png';
      target.image.src = card.dataUrl; target.image.alt = value.title + '（' + value.symbol + '）当前观察时点的分析图'; target.image.width = card.width; target.image.height = card.height;
      if (typeof target.image.decode === 'function') {
        try { await target.image.decode(); } catch { throw new Error('分析图预览无法显示，请重试。'); }
      }
      if (request !== generation) throw new Error('已有新的分享预览，本次生成已取消。');
      target.view.classList.remove('is-actual-size'); target.zoom.setAttribute('aria-pressed', 'false'); target.view.hidden = false;
      target.download.href = card.dataUrl; target.download.download = name; target.download.hidden = false;
      target.file = pngFile(card.dataUrl, name); target.title = value.title; target.share.hidden = !canShare(target.file);
      target.status.textContent = '已在本地生成分析图。';
      target.help.textContent = '点按图片可切换原尺寸查看。' + (target.share.hidden ? '此浏览器不支持系统文件分享，可下载图片。' : '系统分享仅在点击按钮后打开。'); target.help.hidden = false;
      return card.dataUrl;
    } catch (error) {
      if (request === generation) { target.status.setAttribute('role', 'alert'); target.status.textContent = '分析图未生成：' + (error?.message || '本地图片绘制失败，请重试。'); }
      throw error;
    }
  }
  const API = {preview};
  if (typeof module !== 'undefined' && module.exports) module.exports = API;
  if (typeof window !== 'undefined') window.ChanShare = API;
})();
