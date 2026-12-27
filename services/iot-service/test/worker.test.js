// Worker thật qua broker thật. Cần DB, Redis và Mosquitto; CI chưa có Mosquitto nên nằm trong test:mqtt.
import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import net from "node:net";
import { after, before, test } from "node:test";
import { setTimeout as sleep } from "node:timers/promises";
import { Redis } from "ioredis";
import mqtt from "mqtt";
import pg from "pg";
import { DATABASE_URL, MQTT_BROKER_URL, REDIS_URL, mqttAuth } from "../src/env.js";
import { createDedup } from "../src/mqtt/dedup.js";
import { createIngestor } from "../src/mqtt/ingest.js";
import { statusTopic, telemetryTopic } from "../src/mqtt/telemetry.contract.js";
import { startWorker } from "../src/mqtt/worker.js";
import { createFixture } from "./fixtures.js";

const db = new pg.Pool({ connectionString: DATABASE_URL });
const redis = new Redis(REDIS_URL);
const clientIds = [];
let fx, pub;

before(async () => {
    fx = await createFixture(db);
    pub = await mqtt.connectAsync(MQTT_BROKER_URL, mqttAuth);
});
after(async () => {
    for (const clientId of clientIds) {
        const c = await mqtt.connectAsync(MQTT_BROKER_URL, { ...mqttAuth, clientId, clean: true });
        await c.endAsync(); // xoá session còn lưu trên broker
    }
    await pub.endAsync();
    redis.disconnect();
    await fx.cleanup();
    await db.end();
});

const newClientId = () => {
    clientIds.push(`cronks-test-${randomUUID()}`);
    return clientIds.at(-1);
};
async function start(ingestor, clientId = newClientId()) {
    const worker = startWorker({
        ingestor,
        url: MQTT_BROKER_URL,
        auth: mqttAuth,
        clientId,
        retryMs: 20,
        log: () => {},
    });
    await worker.ready;
    return worker;
}
async function until(check) {
    for (let i = 0; i < 250; i += 1) {
        const value = await check();
        if (value) return value;
        await sleep(20);
    }
    assert.fail("quá thời gian chờ");
}
const reading = (code, value) =>
    JSON.stringify({
        msg_id: randomUUID(),
        device_code: code,
        time: new Date().toISOString(),
        readings: [{ metric: "temperature", value, unit: "C" }],
    });
// Worker nhận mọi topic nên bỏ qua tin của test khác đang chạy.
const only = (code, handler) => ({
    telemetry: async (topic, payload) =>
        topic === telemetryTopic(code) ? handler(JSON.parse(payload).readings[0].value) : { result: "stored" },
    status: async () => ({ result: "stored" }),
});

test("số đo và status đi từ broker vào DB", async () => {
    const dev = await fx.device(await fx.plot());
    const worker = await start(createIngestor({ db, dedup: createDedup(redis, 60) }));
    await pub.publishAsync(telemetryTopic(dev.code), reading(dev.code, 25), { qos: 1 });
    await pub.publishAsync(statusTopic(dev.code), JSON.stringify({ device_code: dev.code, status: "online" }), {
        qos: 1,
    });
    const row = await until(
        async () =>
            (
                await db.query(
                    `SELECT l.value, d.status FROM cronks_iot.sensor_latest l
                     JOIN cronks_core.iot_devices d ON d.id = l.device_id
                     WHERE d.id = $1 AND d.status = 'online'`,
                    [dev.id],
                )
            ).rows[0],
    );
    assert.equal(row.value, 25);
    await worker.stop();
});

test("DB tạm lỗi thì thử lại đúng tin đó, giữ nguyên thứ tự", async () => {
    const code = `D-${fx.tag}-RETRY`;
    const got = [];
    let failures = 2;
    const worker = await start(
        only(code, async (value) => {
            if (failures-- > 0) throw new Error("DB tạm lỗi");
            got.push(value);
            return { result: "stored" };
        }),
    );
    await pub.publishAsync(telemetryTopic(code), reading(code, 1), { qos: 1 });
    await pub.publishAsync(telemetryTopic(code), reading(code, 2), { qos: 1 });
    await until(() => got.length === 2);
    assert.deepEqual(got, [1, 2]);
    await worker.stop();
});

test("worker dừng khi chưa ghi xong: broker giữ tin và gửi lại lần chạy sau", async () => {
    const code = `D-${fx.tag}-RESUME`;
    const clientId = newClientId();
    let tries = 0;
    const down = await start(
        only(code, async () => {
            tries += 1;
            throw new Error("DB đang tắt");
        }),
        clientId,
    );
    await pub.publishAsync(telemetryTopic(code), reading(code, 1), { qos: 1 });
    await until(() => tries > 0);
    await down.stop();
    await pub.publishAsync(telemetryTopic(code), reading(code, 2), { qos: 1 }); // gửi lúc worker tắt

    const got = [];
    const up = await start(
        only(code, async (value) => {
            got.push(value);
            return { result: "stored" };
        }),
        clientId,
    );
    await until(() => got.length === 2);
    assert.deepEqual(got, [1, 2]);
    await up.stop();
});

test("broker chưa chạy lúc khởi động: worker chờ rồi tự nhận tin khi broker có lại", async () => {
    const code = `D-${fx.tag}-LATE`;
    const got = [];
    const proxy = net.createServer((socket) => {
        const { hostname, port } = new URL(MQTT_BROKER_URL);
        const upstream = net.connect(Number(port) || 1883, hostname);
        socket.pipe(upstream).pipe(socket);
        for (const s of [socket, upstream]) s.on("error", () => {});
    });
    await new Promise((r) => proxy.listen(0, r));
    const { port } = proxy.address();
    await new Promise((r) => proxy.close(r));

    const logs = [];
    const worker = startWorker({
        ingestor: only(code, async (value) => {
            got.push(value);
            return { result: "stored" };
        }),
        url: `mqtt://127.0.0.1:${port}`,
        auth: mqttAuth,
        clientId: newClientId(),
        log: (m) => logs.push(m),
    });
    await until(() => logs.some((m) => m.startsWith("MQTT lỗi")));
    await new Promise((r) => proxy.listen(port, r));
    await worker.ready;
    await pub.publishAsync(telemetryTopic(code), reading(code, 1), { qos: 1 });
    await until(() => got.length === 1);
    await worker.stop();
    proxy.close();
});
