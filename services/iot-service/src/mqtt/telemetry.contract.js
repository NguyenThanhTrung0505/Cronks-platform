// Gói tin MQTT v1, theo mục 9 "Hợp đồng kỹ thuật chung". Tài liệu: docs/mqtt-contract.md
import { z } from "zod";

// Khoảng đo hợp lệ của cảm biến, khác với ngưỡng OK/WARN theo giống cây (sensor_thresholds).
export const METRICS = {
    temperature: { unit: "C", min: -10, max: 60 },
    humidity: { unit: "%", min: 0, max: 100 },
    soil_moisture: { unit: "%", min: 0, max: 100 },
    light: { unit: "lux", min: 0, max: 200000 },
    ph: { unit: "pH", min: 0, max: 14 },
    ec: { unit: "mS/cm", min: 0, max: 20 },
};

export const MAX_FUTURE_SKEW_MS = 60_000;

export const telemetryTopic = (deviceCode) => `cronks/v1/devices/${deviceCode}/telemetry`;
export const statusTopic = (deviceCode) => `cronks/v1/devices/${deviceCode}/status`;
export const TELEMETRY_FILTER = telemetryTopic("+");
export const STATUS_FILTER = statusTopic("+");

// Độ dài theo iot_devices.device_code; không cho ký tự đặc biệt của topic (/ + #).
const deviceCode = z.string().regex(/^[A-Za-z0-9_-]{1,80}$/);

const telemetrySchema = z.strictObject({
    msg_id: z.string().min(1).max(128),
    device_code: deviceCode,
    time: z.iso.datetime(), // chỉ nhận UTC, kết thúc bằng Z
    readings: z
        .array(
            z.strictObject({
                metric: z.enum(Object.keys(METRICS)),
                value: z.number(),
                unit: z.string(),
                quality: z.enum(["good", "suspect", "estimated"]).default("good"),
            }),
        )
        .min(1),
});

const statusSchema = z.strictObject({ device_code: deviceCode, status: z.enum(["online", "offline"]) });

const reject = (type, detail) => ({ message: null, errors: [{ type, detail }] });

/** Phần chung của mọi loại tin: JSON, schema, device_code khớp topic. */
function parseMessage(schema, topicOf, topic, payload) {
    let json;
    try {
        json = JSON.parse(payload.toString());
    } catch (err) {
        return reject("invalid_json", err.message);
    }
    const result = schema.safeParse(json);
    if (!result.success) return reject("schema_error", z.prettifyError(result.error));
    const { data } = result;
    if (topic !== topicOf(data.device_code)) {
        return reject("schema_error", `device_code ${data.device_code} không khớp topic ${topic}`);
    }
    return { message: data, errors: [] };
}

/** Kiểm tra một tin status. Kết quả cùng dạng với parseTelemetry. */
export const parseStatus = (topic, payload) => parseMessage(statusSchema, statusTopic, topic, payload);

/**
 * Kiểm tra một tin telemetry. Không chạm DB: worker còn phải tra device_code và ô thật.
 *
 * Lỗi cấp tin (JSON, schema, thời gian) -> message = null.
 * Lỗi của riêng một số đo -> bỏ số đo đó, giữ các số đo còn lại.
 *
 * @param {string} topic
 * @param {Buffer|string} payload
 * @param {number} [now] epoch ms
 * @returns {{message: object|null, errors: {type: string, detail: string}[]}}
 *   errors[].type là giá trị của enum cronks_iot.ingest_error_type
 */
export function parseTelemetry(topic, payload, now = Date.now()) {
    const { message: data, errors } = parseMessage(telemetrySchema, telemetryTopic, topic, payload);
    if (!data) return { message: null, errors };
    if (Date.parse(data.time) > now + MAX_FUTURE_SKEW_MS) {
        return reject("other", `time ${data.time} nằm trong tương lai`);
    }

    const seen = new Set();
    const readings = data.readings.filter(({ metric, value, unit }) => {
        const spec = METRICS[metric];
        if (seen.has(metric)) {
            errors.push({ type: "duplicate", detail: `${metric} lặp trong cùng một tin` });
            return false;
        }
        seen.add(metric);
        if (unit !== spec.unit) {
            errors.push({ type: "schema_error", detail: `${metric}: đơn vị "${unit}", cần "${spec.unit}"` });
            return false;
        }
        if (value < spec.min || value > spec.max) {
            errors.push({
                type: "out_of_range",
                detail: `${metric}=${value} ngoài [${spec.min}, ${spec.max}]`,
            });
            return false;
        }
        return true;
    });
    return { message: readings.length ? { ...data, readings } : null, errors };
}
