import { setTimeout as sleep } from "node:timers/promises";
import mqtt from "mqtt";
import { STATUS_FILTER, TELEMETRY_FILTER } from "./telemetry.contract.js";

/**
 * Nhận tin QoS 1 và chỉ báo đã nhận (PUBACK) sau khi ingestor ghi xong.
 * DB tạm hỏng thì thử lại tin đang giữ. Mất kết nối hoặc worker dừng giữa chừng thì không báo
 * đã nhận: broker giữ session theo clientId và gửi lại. Vì vậy mỗi clientId chỉ chạy một worker.
 */
export function startWorker({ ingestor, url, auth, clientId, retryMs = 1000, log = console.log }) {
    const client = mqtt.connect(url, { ...auth, clientId, clean: false, resubscribe: false });
    let setReady;
    const ready = new Promise((resolve) => (setReady = resolve));
    let connection = new AbortController(); // huỷ khi kết nối hiện tại đóng

    client.on("error", (err) => log(`MQTT lỗi: ${err.message || err.code}`));
    client.on("connect", () => {
        connection = new AbortController();
        // Tự đăng ký lại ở mỗi lần kết nối, để broker chưa chạy lúc khởi động cũng không sao.
        client.subscribe([TELEMETRY_FILTER, STATUS_FILTER], { qos: 1 }, (err) => {
            if (err) return log(`MQTT chưa đăng ký được topic: ${err.message}`);
            log("MQTT đã kết nối");
            setReady();
        });
    });
    client.on("close", () => connection.abort());

    async function process({ topic, payload }, signal) {
        const handle = topic.endsWith("/status") ? ingestor.status : ingestor.telemetry;
        for (let wait = retryMs; !signal.aborted; wait = Math.min(wait * 2, 30_000)) {
            try {
                const { result } = await handle(topic, payload);
                if (result === "rejected") log(`Từ chối tin ${topic}, xem ingestion_errors`);
                return true;
            } catch (err) {
                log(`Chưa ghi được tin ${topic}, thử lại sau ${wait}ms: ${err.message || err.code}`);
                await sleep(wait, undefined, { signal }).catch(() => {});
            }
        }
        return false;
    }

    // mqtt.js xử lý lần lượt từng tin và chỉ gửi PUBACK khi done() được gọi.
    client.handleMessage = (packet, done) => {
        const { signal } = connection;
        process(packet, signal).then((ok) => ok && !signal.aborted && done());
    };

    return {
        ready, // xong khi đăng ký topic lần đầu
        async stop() {
            connection.abort();
            await client.endAsync(true);
        },
    };
}
