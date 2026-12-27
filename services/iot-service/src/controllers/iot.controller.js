import { exportQuery, listQuery, plotParams, readingsQuery } from "../common/iot.schema.js";

const send = (res, message, data, extra) =>
    res.json({ status: "success", message, statusCode: 200, data, ...extra });

// Express 5 tự chuyển lỗi của hàm async sang errorHandler.
export const createIotController = (service) => ({
    async listPhysicalPlots(req, res) {
        const { data, meta } = await service.listPhysicalPlots(listQuery.parse(req.query));
        send(res, "Lấy danh sách ô thật thành công.", data, { meta });
    },
    async latest(req, res) {
        const { plotId } = plotParams.parse(req.params);
        send(res, "Lấy chỉ số cảm biến mới nhất thành công.", await service.latest(req.user, plotId));
    },
    async readings(req, res) {
        const { plotId } = plotParams.parse(req.params);
        const query = readingsQuery.parse(req.query);
        send(res, "Lấy lịch sử cảm biến thành công.", await service.readings(req.user, plotId, query));
    },
    async export(req, res) {
        const { filename, type, body } = await service.exportReadings(req.user, exportQuery.parse(req.query));
        res.attachment(filename).type(type).send(body);
    },
});
