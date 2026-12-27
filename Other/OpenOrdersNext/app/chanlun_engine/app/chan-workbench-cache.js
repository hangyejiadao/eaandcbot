(function () {
  'use strict';
  let active;

  function close() {
    if (!active) return;
    active.controller.abort();
    active.client?.close();
    active = null;
  }

  async function boundedRead(entry, delay, read) {
    const parent = entry.controller.signal;
    if (parent.aborted) return null;
    const controller = new AbortController();
    const abort = () => controller.abort();
    parent.addEventListener('abort', abort, {once: true});
    const stopped = new Promise(resolve => controller.signal.addEventListener('abort', () => resolve(null), {once: true}));
    const timer = setTimeout(abort, delay);
    try { return await Promise.race([read(controller.signal), stopped]); }
    catch { return null; }
    finally {
      clearTimeout(timer);
      parent.removeEventListener('abort', abort);
    }
  }

  function prepare() {
    const workspace = window.ChanAccount?.workspaceName;
    const manifest = document.querySelector('meta[name="chanlun-engine-manifest"]')?.content;
    if (!workspace || !/^[a-f0-9]{64}$/.test(manifest || '') || !window.ChanStructureCache) return null;
    if (active?.workspace === workspace && active.manifest === manifest) return active;
    close();
    const entry = active = { workspace, manifest, controller: new AbortController(), client: null };
    const remote = document.querySelector('meta[name="chanlun-standard-structure"]')?.content === 'enabled';
    entry.ready = boundedRead(entry, 2500, async signal => {
      const response = await fetch('engine/manifest.json?sha256=' + manifest, {signal});
      if (!response.ok || signal.aborted) return null;
      const client = await window.ChanStructureCache.create({workspace, manifestBytes: await response.arrayBuffer(),
        expectedManifestSha256: manifest, enabled: true, remote, remoteTimeoutMs: 1800});
      if (active !== entry || signal.aborted || !client.manifestReady) { client.close(); return null; }
      return entry.client = client;
    });
    return entry;
  }

  async function lookup(payload, admitted) {
    const entry = prepare();
    if (!entry) return null;
    let descriptor;
    const hit = await boundedRead(entry, admitted ? 2500 : 1100, async signal => {
      const client = await entry.ready;
      if (!client || signal.aborted) return null;
      descriptor = await window.ChanStructureInput.describe(payload, entry.manifest);
      if (signal.aborted) return null;
      return client.get({workspace: entry.workspace, descriptor, admitted, allowRemote: admitted, signal});
    });
    if (active !== entry) return null;
    return {hit, save: async snapshot => {
      try {
        const client = await entry.ready;
        if (!client || active !== entry) return;
        descriptor ||= await window.ChanStructureInput.describe(payload, entry.manifest);
        if (active === entry) await client.put({workspace: entry.workspace, descriptor, snapshot});
      } catch { /* Browsing and saving notes do not depend on this cache. */ }
    }};
  }

  window.addEventListener('chan-account-locked', close);
  window.ChanWorkbenchCache = Object.freeze({prepare, lookup, close});
})();
