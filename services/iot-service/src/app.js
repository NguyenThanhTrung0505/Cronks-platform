import express from "express";
import { errorHandler, notFound } from "./common/errors.js";
import { readUser } from "./common/user.middleware.js";
import { createIotController } from "./controllers/iot.controller.js";
import { EXPORT_MAX_ROWS, PLOT_ID_KIND } from "./env.js";
import { createIotRepository } from "./repositories/iot.repository.js";
import { createIotRouter } from "./routes/iot.routes.js";
import { createIotService } from "./services/iot.service.js";

export function createApp({ db, plotIdKind = PLOT_ID_KIND, exportMaxRows = EXPORT_MAX_ROWS }) {
    const service = createIotService(createIotRepository(db), { plotIdKind, exportMaxRows });
    const app = express();
    app.disable("x-powered-by");
    app.get("/health", async (req, res) => {
        await db.query("SELECT 1");
        res.json({ data: { status: "ok", time: new Date() } });
    });
    app.use("/api/v1/iot", readUser, createIotRouter(createIotController(service)));
    app.use(() => {
        throw notFound();
    });
    app.use(errorHandler);
    return app;
}
