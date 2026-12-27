// Ghi số đo vào TimescaleDB và chống trùng bằng Redis. Cần DB và Redis, không cần broker.
import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import { readFile } from "node:fs/promises";
import { after, before, test } from "node:test";
import { Redis } from "ioredis";
import pg from "pg";
import { DATABASE_URL, REDIS_URL } from "../src/env.js";
import { createDedup } from "../src/mqtt/dedup.js";
import { createIngestor } from "../src/mqtt/ingest.js";
import { statusTopic, telemetryTopic } from "../src/mqtt/telemetry.contract.js";
import { INSERT_READING, UPSERT_LATEST } from "../src/repositories/ingest.repository.js";
import { createFixture } from "./fixtures.js";

const db = new pg.Pool({ connectionString: DATABASE_URL });
const redis = new Redis(REDIS_URL);
const keys = [];
let fx, ingestor;

before(async () => {
    fx = await createFixture(db);
    ingestor = createIngestor({ db, dedup: createDedup(redis, 60) });
});
after(async () => {
    if (keys.length) await redis.del(keys);
    redis.disconnect();
    await fx.cleanup();
    await db.end();
});

const T0 = "2026-01-06T00:00:00.000Z";
function message(code, { time = T0, value = 25, msgId = randomUUID(), readings } = {}) {
    keys.push(`iot:dedup:${code}:${msgId}`);
    return {
        msg_id: msgId,
        device_code: code,
        time,
        readings: readings ?? [{ metric: "temperature", value, unit: "C" }],
    };
}
const send = (msg, to = ingestor) => to.telemetry(telemetryTopic(msg.device_code), JSON.stringify(msg));
const query = async (sql, ...params) => (await db.query(sql, params)).rows;
const history = (dev) =>
    query("SELECT * FROM cronks_iot.sensor_readings WHERE device_id = $1 ORDER BY time, metric", dev.id);
const latest = (dev) => query("SELECT * FROM cronks_iot.sensor_latest WHERE device_id = $1", dev.id);
const errors = (code) =>
    query("SELECT * FROM cronks_iot.ingestion_errors WHERE device_code = $1 ORDER BY id", code);
const newDevice = async () => fx.device(await fx.plot());

test("SQL của worker đúng bằng SQL trong docs/mqtt-contract.md", async () => {
    const doc = await readFile(new URL("../docs/mqtt-contract.md", import.meta.url), "utf8");
    const blocks = [...doc.matchAll(/```sql\r?\n([\s\S]*?)```/g)].map((m) => m[1]);
    const squash = (s) => s.replace(/\s+/g, " ").trim();
    assert.deepEqual(blocks.map(squash), [INSERT_READING, UPSERT_LATEST].map(squash));
});

test("tin hợp lệ: ghi history, latest, ô thật tra từ thiết bị và last_seen_at", async () => {
    const dev = await newDevice();
    const msg = message(dev.code);
    assert.deepEqual(await send(msg), { result: "stored", inserted: 1 });
    const [row] = await history(dev);
    assert.equal(row.value, 25);
    assert.equal(row.physical_plot_id, dev.physical_plot_id);
    assert.equal(row.msg_id, msg.msg_id);
    assert.equal((await latest(dev))[0].value, 25);
    const [d] = await query("SELECT last_seen_at FROM cronks_core.iot_devices WHERE id = $1", dev.id);
    assert.ok(Date.now() - d.last_seen_at < 60_000);
});

test("tin gửi lại cùng msg_id bị Redis chặn, khoá có thời hạn", async () => {
    const dev = await newDevice();
    const msg = message(dev.code);
    await send(msg);
    assert.deepEqual(await send(msg), { result: "duplicate", inserted: 0 });
    const ttl = await redis.ttl(`iot:dedup:${dev.code}:${msg.msg_id}`);
    assert.ok(ttl > 0 && ttl <= 60);
});

test("hai thiết bị trùng msg_id không chặn nhau", async () => {
    const [a, b] = [await newDevice(), await newDevice()];
    const msgId = randomUUID();
    await send(message(a.code, { msgId }));
    assert.equal((await send(message(b.code, { msgId }))).result, "stored");
});

test("khác msg_id nhưng trùng (thiết bị, metric, time): giữ bản đầu tiên", async () => {
    const dev = await newDevice();
    await send(message(dev.code, { value: 25 }));
    assert.deepEqual(await send(message(dev.code, { value: 26 })), { result: "duplicate", inserted: 0 });
    assert.equal((await history(dev))[0].value, 25);
    assert.equal((await latest(dev))[0].value, 25);
});

test("Redis hỏng: vẫn ghi được và khoá chính DB vẫn chống trùng", async () => {
    const dev = await newDevice();
    const dead = new Redis("redis://127.0.0.1:1", { enableOfflineQueue: false, lazyConnect: true });
    dead.on("error", () => {});
    const warnings = [];
    const offline = createIngestor({ db, dedup: createDedup(dead, 60, (m) => warnings.push(m)) });
    const msg = message(dev.code);
    assert.equal((await send(msg, offline)).result, "stored");
    assert.equal((await send(msg, offline)).result, "duplicate");
    assert.equal((await history(dev)).length, 1);
    assert.ok(warnings.length > 0);
    dead.disconnect();
});

test("DB lỗi giữa chừng: rollback, không đánh dấu đã nhận, gửi lại thì ghi được", async () => {
    const dev = await newDevice();
    const msg = message(dev.code);
    const broken = {
        async connect() {
            const client = await db.connect();
            return {
                query: (sql, params) =>
                    sql === UPSERT_LATEST
                        ? Promise.reject(Object.assign(new Error("mất kết nối"), { code: "08006" }))
                        : client.query(sql, params),
                release: (err) => client.release(err),
            };
        },
    };
    await assert.rejects(send(msg, createIngestor({ db: broken, dedup: createDedup(redis, 60) })));
    assert.equal((await history(dev)).length, 0);
    assert.equal((await send(msg)).result, "stored");
});

test("kết nối DB bị ngắt giữa transaction: báo lỗi để thử lại, tiến trình không sập", async () => {
    const dev = await newDevice();
    const msg = message(dev.code);
    const cut = {
        async connect() {
            const client = await db.connect();
            const query = client.query.bind(client);
            client.query = (sql, params) =>
                sql === INSERT_READING
                    ? query("SELECT pg_terminate_backend(pg_backend_pid())")
                    : query(sql, params);
            return client;
        },
    };
    await assert.rejects(send(msg, createIngestor({ db: cut, dedup: createDedup(redis, 60) })));
    assert.equal((await send(msg)).result, "stored");
});

test("tin đến muộn vào history, không ghi đè latest", async () => {
    const dev = await newDevice();
    await send(message(dev.code, { time: "2026-01-06T00:10:00Z", value: 30 }));
    await send(message(dev.code, { time: "2026-01-06T00:05:00Z", value: 20 }));
    assert.equal((await history(dev)).length, 2);
    assert.equal((await latest(dev))[0].value, 30);
});

test("thiết bị lạ hoặc chưa gắn ô: ghi lỗi, không ghi số đo; đăng ký xong gửi lại thì nhận", async () => {
    const loose = await fx.device(null);
    const msg = message(loose.code);
    assert.equal((await send(msg)).result, "rejected");
    assert.equal((await errors(loose.code))[0].error_type, "unmapped_plot");
    assert.equal((await history(loose)).length, 0);

    const plot = await fx.plot();
    await db.query("UPDATE cronks_core.iot_devices SET physical_plot_id = $2 WHERE id = $1", [loose.id, plot.id]);
    assert.equal((await send(msg)).result, "stored");

    const unknown = `D-${fx.tag}-UNKNOWN`;
    assert.equal((await send(message(unknown))).result, "rejected");
    const [e] = await errors(unknown);
    assert.equal(e.error_type, "unknown_device");
    assert.equal(e.topic, telemetryTopic(unknown));
    assert.equal(JSON.parse(e.raw_payload).device_code, unknown);
});

test("một số đo hỏng: ghi lỗi số đo đó, giữ số đo còn lại", async () => {
    const dev = await newDevice();
    const readings = [
        { metric: "temperature", value: 999, unit: "C" },
        { metric: "humidity", value: 60, unit: "%" },
    ];
    assert.deepEqual(await send(message(dev.code, { readings })), { result: "stored", inserted: 1 });
    assert.deepEqual(
        (await history(dev)).map((r) => r.metric),
        ["humidity"],
    );
    assert.deepEqual(
        (await errors(dev.code)).map((e) => e.error_type),
        ["out_of_range"],
    );
});

test("JSON hỏng và ký tự NUL chỉ ghi lỗi, không làm worker kẹt", async () => {
    const dev = await newDevice();
    const topic = telemetryTopic(dev.code);
    assert.equal((await ingestor.telemetry(topic, Buffer.from('{"a":\0'))).result, "rejected");
    assert.equal((await send(message(dev.code, { msgId: "a\u0000b" }))).result, "rejected");
    assert.deepEqual(
        (await errors(dev.code)).map((e) => e.error_type),
        ["invalid_json", "other"],
    );
    assert.equal((await history(dev)).length, 0);
});

test("status: cập nhật thiết bị, chỉ ghi event khi đổi, không bật lại thiết bị đã tắt", async () => {
    const dev = await newDevice();
    const say = (d, status) =>
        ingestor.status(statusTopic(d.code), JSON.stringify({ device_code: d.code, status }));
    const statusOf = async (d) =>
        (await query("SELECT status FROM cronks_core.iot_devices WHERE id = $1", d.id))[0].status;
    await say(dev, "online");
    await say(dev, "online"); // tin retained được gửi lại mỗi lần worker kết nối
    await say(dev, "offline");
    const events = await query(
        "SELECT status FROM cronks_iot.device_status_events WHERE device_id = $1 ORDER BY time",
        dev.id,
    );
    assert.deepEqual(
        events.map((e) => e.status),
        ["online", "offline"],
    );
    assert.equal(await statusOf(dev), "offline");

    const disabled = await fx.device(await fx.plot(), { status: "disabled" });
    await say(disabled, "online");
    assert.equal(await statusOf(disabled), "disabled");

    const unknown = `D-${fx.tag}-NOSTATUS`;
    assert.equal((await say({ code: unknown }, "online")).result, "rejected");
    assert.equal((await errors(unknown))[0].error_type, "unknown_device");
});
