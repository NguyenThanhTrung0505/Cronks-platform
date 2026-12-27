import { Redis } from "ioredis";
import pg from "pg";
import { createApp } from "./src/app.js";
import {
    DATABASE_URL,
    DEDUP_TTL_SEC,
    MQTT_BROKER_URL,
    MQTT_CLIENT_ID,
    PORT,
    REDIS_URL,
    mqttAuth,
} from "./src/env.js";
import { createDedup } from "./src/mqtt/dedup.js";
import { createIngestor } from "./src/mqtt/ingest.js";
import { startWorker } from "./src/mqtt/worker.js";

// 8 giây: trả lỗi rõ ràng trước khi Gateway tự ngắt ở giây thứ 10 (PROXY_TIMEOUT_MS).
const db = new pg.Pool({
    connectionString: DATABASE_URL,
    statement_timeout: 8000,
    connectionTimeoutMillis: 5000,
});
db.on("error", (err) => console.error(`DB lỗi: ${err.message}`));

// Redis chỉ hỗ trợ chống trùng: lỗi thì báo ngay thay vì xếp hàng chờ.
const redis = new Redis(REDIS_URL, { enableOfflineQueue: false, commandTimeout: 1000 });
redis.on("error", (err) => console.error(`Redis lỗi: ${err.message || err.code}`));

const server = createApp({ db }).listen(PORT, () => {
    console.log(`iot-service đang chạy tại http://localhost:${PORT}`);
});

const ingestor = createIngestor({ db, dedup: createDedup(redis, DEDUP_TTL_SEC) });
const worker = startWorker({ ingestor, url: MQTT_BROKER_URL, auth: mqttAuth, clientId: MQTT_CLIENT_ID });

for (const signal of ["SIGINT", "SIGTERM"]) {
    process.once(signal, async () => {
        server.close();
        await worker.stop();
        redis.disconnect();
        await db.end();
        process.exit(0);
    });
}
