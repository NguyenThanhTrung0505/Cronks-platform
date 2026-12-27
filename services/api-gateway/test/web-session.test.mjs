import { test } from "node:test";
import { once } from "node:events";
import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import express from "express";
import cookieParser from "cookie-parser";
import { OAuth2Client } from "google-auth-library";

// This suite inserts new test accounts. Run only against a disposable local schema.
const url = process.env.CRONKS_TEST_DATABASE_URL;
const origin = "http://localhost:5173";
test(
    "Web sessions, email verification, password reset and Google callback",
    { skip: !url },
    async (t) => {
        const dbUrl = new URL(url);
        assert.ok(["localhost", "127.0.0.1"].includes(dbUrl.hostname));
        assert.equal(dbUrl.pathname, "/cronks_web_test");
        Object.assign(process.env, {
            DATABASE_URL: url,
            CORS_ORIGINS: origin,
            ACCESS_TOKEN_SECRET: randomUUID(),
            ACCESS_TOKEN_EXPIRES: "15m",
            REFRESH_TOKEN_EXPIRES: "7d",
            RESET_TOKEN_EXPIRES: "15m",
            GOOGLE_CLIENT_ID: "test.apps.googleusercontent.com",
            GOOGLE_CLIENT_SECRET: "test",
            GOOGLE_CALLBACK_URL: origin + "/api/v1/auth/google/callback",
            GOOGLE_OAUTH_COOKIE_MAX_AGE: "10m",
            OTP_LENGTH: "6",
            OTP_EXPIRES_IN: "5m",
            OTP_RESEND_COOLDOWN: "0",
            OTP_MAX_ATTEMPTS: "5",
            MAX_FAILED_LOGIN_ATTEMPTS: "5",
            ACCOUNT_LOCK_DURATION: "3m",
            BCRYPT_ROUNDS: "6",
            WINDOWMS: "60000",
            AUTH_RATE_MAX: "100",
            NODE_ENV: "test",
        });
        const { default: transport } =
            await import("../src/common/helpers/mail.helper.js");
        const { default: routes } =
            await import("../src/routes/auth.routes.js");
        const { errorHandler } =
            await import("../src/common/helpers/errors.helper.js");
        let otp;
        t.mock.method(transport, "sendMail", async (msg) => {
            otp = msg.text.match(/\b[0-9]{6}\b/)[0];
        });
        const app = express()
            .use(express.json(), cookieParser())
            .use("/api/v1/auth", routes)
            .use(errorHandler);
        const server = app.listen(0, "127.0.0.1");
        t.after(() => server.close());
        await once(server, "listening");
        const base =
            "http://127.0.0.1:" + server.address().port + "/api/v1/auth";
        let cookie = "";
        async function post(path, data = {}, expected = 200, from = origin) {
            const res = await fetch(base + path, {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "X-Cronks-Web": "1",
                    origin: from,
                    cookie,
                },
                body: JSON.stringify(data),
            });
            const body = res.status === 204 ? null : await res.json();
            assert.equal(
                res.status,
                expected,
                path + " HTTP " + res.status + " " + (body?.message ?? ""),
            );
            const next = res.headers.get("set-cookie");
            if (next) {
                assert.match(next, /HttpOnly/i);
                assert.match(next, /SameSite=Lax/i);
                cookie = next.split(";")[0];
            }
            return body?.data;
        }
        async function me(token, expected) {
            const res = await fetch(base + "/me", {
                headers: { authorization: "Bearer " + token },
            });
            assert.equal(res.status, 200);
            const profile = (await res.json()).data;
            assert.equal(profile.email, expected);
            assert.equal(profile.role, "player");
            assert.equal(profile.status, "active");
            assert.ok(!("passwordHash" in profile));
        }
        const username = "web_" + randomUUID().replaceAll("-", "").slice(0, 14);
        const email = username + "@example.com";
        const password = "Test!7a" + randomUUID();
        const user = await post(
            "/register",
            { username, email, password },
            201,
        );
        assert.ok(!("passwordHash" in user));
        assert.ok(otp);
        await post(
            "/register",
            { username, email: "other" + email, password },
            409,
        );
        await post(
            "/register",
            { username: username + "_2", email, password },
            409,
        );
        await post(
            "/verify-email",
            { email, otp: otp === "100000" ? "100001" : "100000" },
            400,
        );
        await post("/resend-otp", { email });
        await post("/verify-email", { email, otp });
        const login = { identifier: username, password };
        await post("/web/login", login, 403, "https://other.example");
        const data = await post("/web/login", login);
        assert.ok(!("refreshToken" in data));
        await me(data.accessToken, email);
        const old = cookie;
        const fresh = await post("/web/refresh");
        assert.notEqual(old, cookie);
        assert.ok(!("refreshToken" in fresh));
        await me(fresh.accessToken, email);
        await post("/web/logout", {}, 204);
        await post("/web/refresh", {}, 401);
        await post("/forgot-password", { email });
        const { resetToken } = await post("/forgot-password/verify-otp", {
            email,
            otp,
        });
        const changed = "New!9a" + randomUUID();
        await post("/reset-password", {
            resetToken,
            newPassword: changed,
            confirmPassword: changed,
        });
        await post("/web/login", login, 401);
        const native = await post("/login", {
            identifier: email,
            password: changed,
        });
        assert.ok(native.refreshToken);
        await me(native.accessToken, email);
        const googleEmail = "g" + email;
        t.mock.method(OAuth2Client.prototype, "getToken", async () => ({
            tokens: { id_token: "fixture" },
        }));
        t.mock.method(OAuth2Client.prototype, "verifyIdToken", async () => ({
            getPayload: () => ({
                sub: randomUUID(),
                email: googleEmail,
                email_verified: true,
                name: "Test player",
            }),
        }));
        const start = await fetch(base + "/google", { redirect: "manual" });
        assert.equal(start.status, 302);
        const google = new URL(start.headers.get("location"));
        assert.equal(google.origin, "https://accounts.google.com");
        assert.equal(google.searchParams.get("code_challenge_method"), "S256");
        const back = await fetch(
            base +
                "/google/callback?code=fixture&state=" +
                google.searchParams.get("state"),
            {
                redirect: "manual",
                headers: {
                    cookie: start.headers.get("set-cookie").split(";")[0],
                },
            },
        );
        assert.equal(
            back.headers.get("location"),
            origin + "/auth/callback?status=success",
        );
        const oauth = back.headers
            .getSetCookie()
            .find((c) => c.startsWith("refreshToken="));
        assert.match(oauth, /HttpOnly/i);
        cookie = oauth.split(";")[0];
        const authorized = await post("/web/refresh");
        await me(authorized.accessToken, googleEmail);
        await post("/web/logout", {}, 204);
    },
);
