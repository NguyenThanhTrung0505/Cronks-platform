import { ZodError } from "zod";

export class AppError extends Error {
    constructor(statusCode, message) {
        super(message);
        this.statusCode = statusCode;
    }
}
export const unauthorized = () => new AppError(401, "Chưa xác thực hoặc token không hợp lệ");
export const forbidden = () => new AppError(403, "Bạn không có quyền thực hiện thao tác này");
export const notFound = (message = "Không tìm thấy tài nguyên") => new AppError(404, message);

// Express nhận diện error handler qua đủ 4 tham số.
export function errorHandler(err, req, res, next) {
    let { statusCode, message } = err;
    if (err instanceof ZodError) {
        const { path, message: detail } = err.issues[0];
        statusCode = 400;
        message = `Dữ liệu không hợp lệ: ${[...path, detail].join(": ")}`;
    } else if (err.code === "57014") {
        statusCode = 503; // statement_timeout của PostgreSQL
        message = "Truy vấn quá lâu, hãy thu hẹp khoảng thời gian";
    } else if (!(err instanceof AppError)) {
        console.error(`[${req.get("x-request-id") ?? "-"}]`, err);
        statusCode = 500;
        message = "Internal Server Error";
    }
    res.status(statusCode).json({ status: "error", statusCode, message });
}
