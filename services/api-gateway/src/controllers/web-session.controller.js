import ms from "ms";
import {
    FRONTEND_URL,
    REFRESH_TOKEN_COOKIE_NAME,
    REFRESH_TOKEN_EXPIRES,
} from "../common/constant/app.constant";
import {
    ForbiddenException,
    UnAuthorizedException,
} from "../common/helpers/errors.helper";
import { responseSuccess } from "../common/helpers/response.helper";
import AuthService from "../services/auth.service";

// A browser uses one HTTPS origin (Vite proxies /api in local development).
// Keep the existing JSON refresh-token contract for native clients.
export const sessionCookie = {
    path: "/api/v1/auth/web",
    sameSite: "lax",
    httpOnly: true,
    secure:
        process.env.NODE_ENV === "production" ||
        FRONTEND_URL?.startsWith("https://") === true,
};

export function webOnly(req, res, next) {
    res.set("Cache-Control", "no-store");
    if (
        req.path !== "/web/login" &&
        (!req.body ||
            Array.isArray(req.body) ||
            Object.keys(req.body).length > 0)
    ) {
        return next(new ForbiddenException("Yêu cầu phiên không hợp lệ"));
    }
    if (
        !FRONTEND_URL ||
        req.get("origin") !== FRONTEND_URL ||
        req.get("x-cronks-web") !== "1" ||
        !req.is("application/json")
    ) {
        return next(new ForbiddenException("Yêu cầu Web không hợp lệ"));
    }
    next();
}

export function setWebCookie(res, refreshToken) {
    res.cookie(REFRESH_TOKEN_COOKIE_NAME, refreshToken, {
        ...sessionCookie,
        maxAge: ms(REFRESH_TOKEN_EXPIRES),
    });
}

function issue(res, { refreshToken, accessToken, expiresIn }) {
    setWebCookie(res, refreshToken);
    res.json(responseSuccess({ accessToken, expiresIn }));
}

export async function loginWeb(req, res) {
    const data = await AuthService.login(
        { ...req.body, userAgent: req.get("user-agent") },
        req.ip,
    );
    issue(res, data);
}

export async function refreshWeb(req, res) {
    const refreshToken = req.cookies?.[REFRESH_TOKEN_COOKIE_NAME];
    if (!refreshToken) throw new UnAuthorizedException();
    const data = await AuthService.refresh(
        { refreshToken },
        req.get("user-agent"),
        req.ip,
    );
    issue(res, data);
}

export async function logoutWeb(req, res) {
    const refreshToken = req.cookies?.[REFRESH_TOKEN_COOKIE_NAME];
    res.clearCookie(REFRESH_TOKEN_COOKIE_NAME, sessionCookie);
    if (refreshToken) await AuthService.logout({ refreshToken });
    res.status(204).end();
}
