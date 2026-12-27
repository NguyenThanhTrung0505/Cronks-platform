import { z } from "zod";
import { unauthorized } from "./errors.js";

const userSchema = z.object({ id: z.uuid(), role: z.enum(["player", "farmer", "admin"]) });

// Gateway đã xác thực JWT rồi gửi các header này. Service không tự kiểm tra token,
// nên không được mở cổng ra ngoài mạng nội bộ.
export function readUser(req, res, next) {
    const result = userSchema.safeParse({ id: req.get("x-user-id"), role: req.get("x-user-role") });
    if (!result.success) throw unauthorized();
    req.user = result.data;
    next();
}
