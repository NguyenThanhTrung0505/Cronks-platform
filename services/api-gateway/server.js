import express from "express";
import cors from "cors";
import helmet from "helmet";
import { errorHandler } from "./src/common/helpers/errors.helper";
import {
    CORS_ORIGINS,
    GLOBAL_RATE_MAX,
    GLOBAL_TIME,
    PORT,
} from "./src/common/constant/app.constant";
import { requestIdMiddleware } from "./src/common/middlewares/requestId.middleware";
import rootRouter from "./src/routes/root.routes";
import { createRateLimit } from "./src/common/middlewares/rateLimit.middleware";
import morgan from "morgan";
import cookieParser from "cookie-parser";
import { setupSwagger } from "./src/common/helpers/swagger.helper";

const app = express();

app.set("trust proxy", 1);
// OAuth callback query parameters contain transient authorization codes.
app.use(morgan("dev", { skip: (req) => req.path === "/api/v1/auth/google/callback" }));

app.use(helmet());
app.use(cors());

app.use(requestIdMiddleware);

app.use(cookieParser());
app.use(express.urlencoded({ extended: true }));

const limiter = createRateLimit({
    windowMs: GLOBAL_TIME,
    max: GLOBAL_RATE_MAX,
});

setupSwagger(app);
app.use("/api/v1", limiter, rootRouter);
app.use(errorHandler);

const port = PORT || 3000;

app.listen(port, () => {
    console.log(`API Gateway listening on port ${port}`);
});
