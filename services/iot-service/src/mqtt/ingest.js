import {
    findDevice,
    saveErrors,
    saveReading,
    saveStatus,
    touchDevice,
} from "../repositories/ingest.repository.js";
import { parseStatus, parseTelemetry } from "./telemetry.contract.js";

// Lỗi do chính dữ liệu của tin (class 22, 23): thử lại bao nhiêu lần cũng hỏng.
const isBadData = (err) => /^2[23]/.test(err.code ?? "");

const rejected = { result: "rejected", inserted: 0 };
const duplicate = { result: "duplicate", inserted: 0 };

/**
 * Xử lý từng tin MQTT. Ném lỗi khi DB tạm thời không dùng được, nơi gọi phải thử lại;
 * mọi trường hợp khác đều trả về kết quả, tin hỏng được ghi vào ingestion_errors.
 */
export function createIngestor({ db, dedup }) {
    async function transaction(work) {
        const client = await db.connect();
        let failure;
        // Pool không nghe lỗi của kết nối đang được dùng; thiếu dòng này thì DB ngắt sẽ làm sập tiến trình.
        // Câu lệnh đang chạy vẫn báo lỗi như thường.
        const ignore = () => {};
        client.on?.("error", ignore);
        try {
            await client.query("BEGIN");
            const result = await work(client);
            await client.query("COMMIT");
            return result;
        } catch (err) {
            failure = err;
            await client.query("ROLLBACK").catch(() => {});
            throw err;
        } finally {
            client.off?.("error", ignore);
            // Bỏ hẳn kết nối hỏng thay vì trả lại pool.
            client.release(failure && !isBadData(failure) ? failure : undefined);
        }
    }

    async function process(topic, payload, { message, errors }, save) {
        try {
            return await transaction(async (client) => {
                await saveErrors(client, topic, payload, errors);
                if (!message) return rejected;
                const device = await findDevice(client, message.device_code);
                if (!device) {
                    const detail = `Chưa đăng ký thiết bị ${message.device_code}`;
                    await saveErrors(client, topic, payload, [{ type: "unknown_device", detail }]);
                    return rejected;
                }
                return save(client, device, message);
            });
        } catch (err) {
            if (!isBadData(err)) throw err;
            await saveErrors(db, topic, payload, [{ type: "other", detail: err.message }]);
            return rejected;
        }
    }

    return {
        async telemetry(topic, payload) {
            const parsed = parseTelemetry(topic, payload);
            if (parsed.message && (await dedup.seen(parsed.message))) return duplicate;

            const outcome = await process(topic, payload, parsed, async (client, device, message) => {
                if (!device.physicalPlotId) {
                    const detail = `Thiết bị ${message.device_code} chưa gắn ô thật`;
                    await saveErrors(client, topic, payload, [{ type: "unmapped_plot", detail }]);
                    return rejected;
                }
                let inserted = 0;
                for (const reading of message.readings) {
                    inserted += await saveReading(client, device, message, reading);
                }
                await touchDevice(client, device.id);
                return inserted ? { result: "stored", inserted } : duplicate;
            });
            // Tin bị từ chối không đánh dấu, để đăng ký thiết bị xong gửi lại vẫn được nhận.
            if (outcome.result !== "rejected") await dedup.mark(parsed.message);
            return outcome;
        },

        status: (topic, payload) =>
            process(topic, payload, parseStatus(topic, payload), async (client, device, message) => {
                await saveStatus(client, device.id, message.status);
                return { result: "stored", inserted: 0 };
            }),
    };
}
