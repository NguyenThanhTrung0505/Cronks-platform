import { existsSync } from "node:fs";
import { fileURLToPath } from "node:url";

const file = fileURLToPath(new URL("../.env", import.meta.url));
if (existsSync(file)) process.loadEnvFile(file); // biến môi trường có sẵn được ưu tiên

// Mặc định khớp .env.example ở thư mục gốc.
export const DATABASE_URL =
    process.env.DATABASE_URL ?? "postgresql://cronks:cronks_secret@localhost:5433/cronks_db";
export const MQTT_BROKER_URL = process.env.MQTT_BROKER_URL ?? "mqtt://localhost:1883";
export const mqttAuth = {
    username: process.env.MQTT_USERNAME || undefined,
    password: process.env.MQTT_PASSWORD || undefined,
};
// Broker nhớ tin chưa xử lý theo mã này. Chạy hai worker thì phải đặt hai mã khác nhau.
export const MQTT_CLIENT_ID = process.env.MQTT_CLIENT_ID || "cronks-iot-worker";
export const REDIS_URL = process.env.REDIS_URL ?? "redis://:cronks_redis_secret@localhost:6379";
export const PORT = Number(process.env.PORT) || 3002; // khớp IOT_SERVICE_URL của Gateway

// {plotId} của /iot/plots/{plotId}/* là ô thật (physical, theo DEC-20261216-04) hay ô ảo (virtual).
export const PLOT_ID_KIND = process.env.PLOT_ID_KIND || "physical";
if (!["physical", "virtual"].includes(PLOT_ID_KIND)) throw new Error("PLOT_ID_KIND phải là physical hoặc virtual");

export const EXPORT_MAX_ROWS = Number(process.env.EXPORT_MAX_ROWS) || 100_000;
// Tin gửi lại trong thời gian này bị Redis chặn. Quá hạn thì khoá chính của sensor_readings chặn.
export const DEDUP_TTL_SEC = Number(process.env.DEDUP_TTL_SEC) || 86_400;
