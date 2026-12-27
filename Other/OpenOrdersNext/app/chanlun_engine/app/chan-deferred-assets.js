(function () {
  'use strict';
  const pending = new Map();
  const paths = {
    chart: 'app/chart-bridge.js',
    learning: 'app/workbench-learning.js',
    share: 'vendor/ui/qrcode/qrcode.js',
    examples: 'fixtures/examples.json',
  };

  function url(name) {
    const path = paths[name];
    const tagged = document.querySelector('meta[name="chanlun-feature-' + name + '"]')?.content;
    if (tagged?.startsWith(path + '?sha256=') && /^[a-f0-9]{64}$/.test(tagged.slice(path.length + 8))) {
      return new URL(tagged, document.baseURI).href;
    }
    return new URL(path, document.baseURI).href;
  }

  function once(name, load) {
    if (!pending.has(name)) {
      const result = Promise.resolve().then(load).catch(error => {
        pending.delete(name);
        throw error;
      });
      pending.set(name, result);
    }
    return pending.get(name);
  }

  function script(name) {
    return new Promise((resolve, reject) => {
      const node = document.createElement('script');
      node.src = url(name);
      node.onload = resolve;
      node.onerror = () => { node.remove(); reject(new Error('组件未载入，请检查网络后重试。')); };
      document.head.append(node);
    });
  }

  let chartHints = false;
  function prepareChart() {
    if (chartHints) return;
    chartHints = true;
    const directory = new URL('../vendor/research-charts/', url('chart'));
    for (const asset of ['src/index.js?v=0.30.4', 'src/data.js', 'src/indicators.js', 'src/drawings.js']) {
      const link = document.createElement('link');
      link.rel = 'modulepreload';
      link.href = new URL(asset, directory).href;
      document.head.append(link);
    }
    const vendor = document.createElement('link');
    vendor.rel = 'preload';
    vendor.as = 'script';
    vendor.href = new URL('vendor/lightweight-charts-5.2.1.js', directory).href;
    document.head.append(vendor);
  }

  window.ChanDeferredAssets = Object.freeze({
    chart: () => once('chart', async () => {
      if (!window.ChanChart) {
        prepareChart();
        await import(url('chart'));
      }
      if (!window.ChanChart) throw new Error('绘图组件未能载入。');
      return window.ChanChart;
    }),
    learning: () => once('learning', async () => {
      if (!window.ChanLearning) await script('learning');
      if (!window.ChanLearning) throw new Error('学习组件未能载入。');
      return window.ChanLearning;
    }),
    qr: () => once('share', async () => {
      if (!window.qrcode) await script('share');
      if (!window.qrcode) throw new Error('二维码组件未能载入。');
    }),
    examples: () => once('examples', async () => {
      const response = await fetch(url('examples'), {signal: AbortSignal.timeout(20000)});
      if (!response.ok) throw new Error('合成案例未能载入。');
      const rows = await response.json();
      if (!Array.isArray(rows) || !rows.length || rows.some(row => row.synthetic !== true)) {
        throw new Error('合成案例格式无效。');
      }
      return rows;
    }),
  });
})();
