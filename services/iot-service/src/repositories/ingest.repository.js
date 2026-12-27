// Hai câu này phải giống docs/mqtt-contract.md; test/ingest.test.js so sánh chúng.
export const INSERT_READING = `INSERT INTO cronks_iot.sensor_readings
  (time, device_id, physical_plot_id, metric, value, unit, quality, msg_id)
VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
ON CONFLICT (device_id, metric, time) DO NOTHING`;

export const UPSERT_LATEST = `INSERT INTO cronks_iot.sensor_latest AS l
  (measured_at, device_id, physical_plot_id, metric, value, unit)
VALUES ($1, $2, $3, $4, $5, $6)
ON CONFLICT (device_id, metric) DO UPDATE SET
  measured_at = EXCLUDED.measured_at, physical_plot_id = EXCLUDED.physical_plot_id,
  value = EXCLUDED.value, unit = EXCLUDED.unit, received_at = now()
WHERE EXCLUDED.measured_at > l.measured_at`;

// PostgreSQL không lưu được ký tự NUL trong text.
const text = (value, max) => String(value).replaceAll("\0", "").slice(0, max);

export async function findDevice(client, deviceCode) {
    const { rows } = await client.query(
        `SELECT id, physical_plot_id AS "physicalPlotId", status
         FROM cronks_core.iot_devices WHERE device_code = $1`,
        [deviceCode],
    );
    return rows[0];
}

/** Trả về số dòng history được thêm mới (0 nếu trùng). */
export async function saveReading(client, device, message, { metric, value, unit, quality }) {
    const row = [message.time, device.id, device.physicalPlotId, metric, value, unit];
    const { rowCount } = await client.query(INSERT_READING, [...row, quality, message.msg_id]);
    await client.query(UPSERT_LATEST, row);
    return rowCount;
}

export const touchDevice = (client, deviceId) =>
    client.query("UPDATE cronks_core.iot_devices SET last_seen_at = now() WHERE id = $1", [deviceId]);

/** Đổi trạng thái và ghi event. Không làm gì nếu trạng thái không đổi hoặc thiết bị đã bị tắt. */
export const saveStatus = (client, deviceId, status) =>
    client.query(
        `WITH changed AS (
           UPDATE cronks_core.iot_devices SET status = $2
           WHERE id = $1 AND status NOT IN ($2, 'disabled') RETURNING id
         )
         INSERT INTO cronks_iot.device_status_events (time, device_id, status)
         SELECT clock_timestamp(), id, $2 FROM changed`,
        [deviceId, status],
    );

export async function saveErrors(client, topic, payload, errors) {
    const deviceCode = topic.split("/")[3] ?? "";
    for (const { type, detail } of errors) {
        await client.query(
            `INSERT INTO cronks_iot.ingestion_errors (topic, device_code, error_type, detail, raw_payload)
             VALUES ($1, $2, $3, $4, $5)`,
            [text(topic, 500), text(deviceCode, 80), type, text(detail, 1000), text(payload, 8192)],
        );
    }
}
