// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// 侧栏折叠和整栏隐藏状态保存在当前浏览器中，并在所有页面间保持一致。
(() => {
    const sidebar = document.getElementById("appSidebar");
    if (!sidebar) {
        return;
    }

    const hideButton = document.getElementById("appSidebarHide");
    const showButton = document.getElementById("appSidebarShow");
    const hiddenKey = "openorders.sidebar.hidden";
    const collapsedKey = "openorders.sidebar.collapsed";
    const sections = [...document.querySelectorAll("[data-nav-section]")];

    const readCollapsedSections = () => {
        try {
            const value = JSON.parse(localStorage.getItem(collapsedKey) || "[]");
            return new Set(Array.isArray(value) ? value.filter(item => typeof item === "string") : []);
        } catch {
            return new Set();
        }
    };

    const collapsedSections = readCollapsedSections();

    const preserveCollapsedSections = () => {
        try {
            localStorage.setItem(collapsedKey, JSON.stringify([...collapsedSections]));
        } catch {
            // 浏览器禁用本地存储时仅保留当前页面内的折叠状态。
        }
    };

    const setSidebarHidden = (hidden, moveFocus = false) => {
        document.body.classList.toggle("sidebar-hidden", hidden);
        hideButton?.setAttribute("aria-expanded", String(!hidden));
        showButton?.setAttribute("aria-expanded", String(!hidden));
        try {
            localStorage.setItem(hiddenKey, String(hidden));
        } catch {
            // 浏览器禁用本地存储时仅保留当前页面内的隐藏状态。
        }
        if (moveFocus) {
            (hidden ? showButton : hideButton)?.focus();
        }
    };

    const setSectionCollapsed = (section, collapsed) => {
        const toggle = section.querySelector(".app-nav-toggle");
        const items = section.querySelector(".app-nav-items");
        section.classList.toggle("is-collapsed", collapsed);
        toggle?.setAttribute("aria-expanded", String(!collapsed));
        if (items) {
            items.hidden = collapsed;
        }
    };

    sections.forEach(section => {
        const name = section.dataset.navSection;
        const toggle = section.querySelector(".app-nav-toggle");
        if (!name || !toggle) {
            return;
        }

        setSectionCollapsed(section, collapsedSections.has(name));
        toggle.addEventListener("click", () => {
            const collapsed = !section.classList.contains("is-collapsed");
            setSectionCollapsed(section, collapsed);
            if (collapsed) {
                collapsedSections.add(name);
            } else {
                collapsedSections.delete(name);
            }
            preserveCollapsedSections();
        });
    });

    hideButton?.addEventListener("click", () => setSidebarHidden(true, true));
    showButton?.addEventListener("click", () => setSidebarHidden(false, true));
    setSidebarHidden(document.body.classList.contains("sidebar-hidden"));
})();
