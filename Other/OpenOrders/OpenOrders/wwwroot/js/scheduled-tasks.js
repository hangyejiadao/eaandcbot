(() => {
    "use strict";

    document.querySelectorAll("details[data-task-result]").forEach(details => {
        let state = "idle";
        details.addEventListener("toggle", async () => {
            if (!details.open || state === "loading" || state === "loaded") {
                return;
            }
            state = "loading";
            const status = details.querySelector("[data-result-status]");
            const content = details.querySelector("[data-result-content]");
            const controller = new AbortController();
            const timeout = setTimeout(() => controller.abort(), 15000);
            status.textContent = "正在读取结果…";
            try {
                const response = await fetch(details.dataset.taskResult, {
                    credentials: "same-origin",
                    cache: "no-store",
                    headers: { Accept: "application/json" },
                    signal: controller.signal
                });
                if (!response.ok || !response.headers.get("content-type")?.includes("application/json")) {
                    throw new Error("结果读取失败，请刷新页面后重试。");
                }
                const result = await response.json();
                const parts = [];
                if (result.error) {
                    parts.push(`执行错误：\n${result.error}`);
                }
                if (result.result) {
                    parts.push(result.result);
                }
                content.textContent = parts.join("\n\n");
                content.hidden = parts.length === 0;
                status.textContent = parts.length === 0 ? "暂无执行结果。" : "最近一次执行的完整内容：";
                state = "loaded";
            } catch {
                status.textContent = "结果读取失败。关闭后重新展开可重试，登录失效时请刷新页面。";
                state = "idle";
            } finally {
                clearTimeout(timeout);
            }
        });
    });
})();
