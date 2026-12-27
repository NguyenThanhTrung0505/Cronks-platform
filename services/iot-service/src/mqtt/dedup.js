/**
 * Nhớ msg_id đã xử lý trong Redis để bỏ qua tin gửi lại mà không phải chạm DB.
 *
 * Chỉ đánh dấu SAU khi DB đã commit: nếu đánh dấu trước rồi worker chết giữa chừng,
 * tin gửi lại sẽ bị coi là trùng và mất số đo. Redis hỏng thì coi như chưa thấy,
 * khoá chính (device_id, metric, time) của sensor_readings vẫn chặn trùng.
 */
export function createDedup(redis, ttlSec, warn = console.warn) {
    const key = ({ device_code, msg_id }) => `iot:dedup:${device_code}:${msg_id}`;
    const attempt = async (command) => {
        try {
            return await command();
        } catch (err) {
            warn(`Redis lỗi, tạm chống trùng bằng DB: ${err.message}`);
            return null;
        }
    };
    return {
        seen: async (message) => (await attempt(() => redis.exists(key(message)))) === 1,
        mark: (message) => attempt(() => redis.set(key(message), "1", "EX", ttlSec)),
    };
}
