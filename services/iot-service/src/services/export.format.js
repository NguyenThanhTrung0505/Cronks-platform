const COLUMNS = {
    measured_at_utc: (r) => r.measuredAt.toISOString(),
    plot_code: (r) => r.plotCode,
    plot_name: (r) => r.plotName,
    device_code: (r) => r.deviceCode,
    metric: (r) => r.metric,
    value: (r) => r.value,
    unit: (r) => r.unit,
    quality: (r) => r.quality,
    simulated: (r) => r.simulated,
};

function cell(raw) {
    if (typeof raw !== "string") return raw === null ? "" : String(raw);
    // Excel chạy ô bắt đầu bằng = + - @ như công thức, nên thêm dấu ' phía trước.
    const value = /^\s*[=+@-]/.test(raw) ? `'${raw}` : raw;
    return /[",\r\n]/.test(value) ? `"${value.replaceAll('"', '""')}"` : value;
}

// BOM để Excel đọc đúng tiếng Việt.
export function toCsv(rows) {
    const lines = [Object.keys(COLUMNS), ...rows.map((r) => Object.values(COLUMNS).map((get) => cell(get(r))))];
    return `\uFEFF${lines.map((line) => line.join(",")).join("\r\n")}\r\n`;
}

export const toJson = (rows, { from, to }) =>
    JSON.stringify({ from, to, timezone: "UTC", count: rows.length, readings: rows });
