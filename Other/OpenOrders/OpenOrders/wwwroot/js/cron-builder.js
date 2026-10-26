// 定时微信消息的 Cron 可视化配置：按频率、时间等选项生成五段 Cron 表达式，
// 也可切换到自定义模式直接填写。生成的表达式写入表单的 Cron 字段后随表单提交，
// 服务端仍按原规则校验，页面脚本不可用时可直接使用自定义模式。
(function () {
    "use strict";

    var weekdayNames = { "0": "周日", "1": "周一", "2": "周二", "3": "周三", "4": "周四", "5": "周五", "6": "周六" };
    var panelsByMode = {
        minutes: ["minutes"],
        hourly: ["minuteOfHour"],
        daily: ["time"],
        weekly: ["time", "weekdays"],
        monthly: ["time", "dayOfMonth"],
        custom: []
    };

    function pad(value) {
        return String(value).padStart(2, "0");
    }

    function clampInt(value, min, max, fallback) {
        var parsed = parseInt(value, 10);
        if (isNaN(parsed)) {
            return fallback;
        }
        return Math.min(max, Math.max(min, parsed));
    }

    function parseCron(expression) {
        var parts = (expression || "").trim().split(/\s+/);
        if (parts.length !== 5) {
            return { mode: "custom" };
        }
        var minute = parts[0], hour = parts[1], day = parts[2], month = parts[3], weekday = parts[4];
        var interval = minute.match(/^\*\/(\d{1,2})$/);
        if (interval && hour === "*" && day === "*" && month === "*" && weekday === "*") {
            return { mode: "minutes", interval: interval[1] };
        }
        if (/^\d{1,2}$/.test(minute) && hour === "*" && day === "*" && month === "*" && weekday === "*") {
            return { mode: "hourly", minuteOfHour: minute };
        }
        if (/^\d{1,2}$/.test(minute) && /^\d{1,2}$/.test(hour) && day === "*" && month === "*" && weekday === "*") {
            return { mode: "daily", minute: minute, hour: hour };
        }
        if (/^\d{1,2}$/.test(minute) && /^\d{1,2}$/.test(hour) && day === "*" && month === "*" && /^[\d,]+$/.test(weekday)) {
            return { mode: "weekly", minute: minute, hour: hour, weekdays: weekday.split(",") };
        }
        if (/^\d{1,2}$/.test(minute) && /^\d{1,2}$/.test(hour) && /^\d{1,2}$/.test(day) && month === "*" && weekday === "*") {
            return { mode: "monthly", minute: minute, hour: hour, dayOfMonth: day };
        }
        return { mode: "custom" };
    }

    document.addEventListener("DOMContentLoaded", function () {
        var modeSelect = document.getElementById("cronMode");
        var cronInput = document.getElementById("Cron");
        if (!modeSelect || !cronInput) {
            return;
        }
        var intervalInput = document.getElementById("cronInterval");
        var minuteInput = document.getElementById("cronMinute");
        var timeInput = document.getElementById("cronTime");
        var dayInput = document.getElementById("cronDay");
        var summary = document.getElementById("cronSummary");
        var weekdayBoxes = Array.prototype.slice.call(document.querySelectorAll("input[name='cronWeekday']"));
        var panels = Array.prototype.slice.call(document.querySelectorAll("[data-cron-panel]"));

        function selectedWeekdays() {
            return weekdayBoxes.filter(function (box) { return box.checked; })
                .map(function (box) { return box.value; });
        }

        function timeParts() {
            var value = timeInput && timeInput.value ? timeInput.value : "09:00";
            var pieces = value.split(":");
            return { hour: clampInt(pieces[0], 0, 23, 9), minute: clampInt(pieces[1], 0, 59, 0) };
        }

        function buildCron() {
            var mode = modeSelect.value;
            panels.forEach(function (panel) {
                var names = panel.getAttribute("data-cron-panel").split(" ");
                panel.hidden = names.every(function (name) {
                    return panelsByMode[mode].indexOf(name) === -1;
                });
            });
            cronInput.readOnly = mode !== "custom";
            if (mode === "custom") {
                if (summary) {
                    summary.textContent = "直接填写五段 Cron 表达式（分 时 日 月 周），例如 0 9 * * * 表示每天 9:00。";
                }
                return;
            }
            var expression = "";
            var description = "";
            var time = timeParts();
            if (mode === "minutes") {
                var interval = clampInt(intervalInput.value, 1, 59, 30);
                intervalInput.value = interval;
                expression = "*/" + interval + " * * * *";
                description = "每 " + interval + " 分钟执行一次。";
            } else if (mode === "hourly") {
                var minuteOfHour = clampInt(minuteInput.value, 0, 59, 0);
                minuteInput.value = minuteOfHour;
                expression = minuteOfHour + " * * * *";
                description = "每小时第 " + minuteOfHour + " 分钟执行。";
            } else if (mode === "daily") {
                expression = time.minute + " " + time.hour + " * * *";
                description = "每天 " + pad(time.hour) + ":" + pad(time.minute) + " 执行。";
            } else if (mode === "weekly") {
                var days = selectedWeekdays();
                if (days.length === 0) {
                    days = ["1"];
                    weekdayBoxes.forEach(function (box) { box.checked = box.value === "1"; });
                }
                expression = time.minute + " " + time.hour + " * * " + days.join(",");
                description = "每" + days.map(function (day) { return weekdayNames[day]; }).join("、")
                    + " " + pad(time.hour) + ":" + pad(time.minute) + " 执行。";
            } else if (mode === "monthly") {
                var dayOfMonth = clampInt(dayInput.value, 1, 31, 1);
                dayInput.value = dayOfMonth;
                expression = time.minute + " " + time.hour + " " + dayOfMonth + " * *";
                description = "每月 " + dayOfMonth + " 号 " + pad(time.hour) + ":" + pad(time.minute) + " 执行。";
            }
            cronInput.value = expression;
            if (summary) {
                summary.textContent = description + " Cron：" + expression;
            }
        }

        function applyParsed(parsed) {
            modeSelect.value = parsed.mode;
            if (parsed.mode === "minutes") {
                intervalInput.value = parsed.interval;
            } else if (parsed.mode === "hourly") {
                minuteInput.value = parsed.minuteOfHour;
            } else if (parsed.mode === "daily" || parsed.mode === "weekly" || parsed.mode === "monthly") {
                timeInput.value = pad(parsed.hour) + ":" + pad(parsed.minute);
            }
            if (parsed.mode === "weekly" && parsed.weekdays) {
                weekdayBoxes.forEach(function (box) {
                    box.checked = parsed.weekdays.indexOf(box.value) !== -1;
                });
            }
            if (parsed.mode === "monthly") {
                dayInput.value = parsed.dayOfMonth;
            }
        }

        applyParsed(parseCron(cronInput.value));
        buildCron();
        [modeSelect, intervalInput, minuteInput, timeInput, dayInput].forEach(function (element) {
            if (element) {
                element.addEventListener("change", buildCron);
                element.addEventListener("input", buildCron);
            }
        });
        weekdayBoxes.forEach(function (box) {
            box.addEventListener("change", buildCron);
        });
    });
})();
