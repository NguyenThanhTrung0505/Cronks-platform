import { z } from "zod";
import { METRICS } from "../mqtt/telemetry.contract.js";

export const BUCKETS = { "1m": 60, "15m": 900, "1h": 3600 }; // giây
export const MAX_POINTS = 10_000;

const metric = z.enum(Object.keys(METRICS));
const range = { from: z.iso.datetime({ offset: true }), to: z.iso.datetime({ offset: true }) };
const seconds = ({ from, to }) => (Date.parse(to) - Date.parse(from)) / 1000;
const ordered = [(q) => seconds(q) > 0, { message: "phải sau from", path: ["to"] }];

export const plotParams = z.object({ plotId: z.uuid() });

export const listQuery = z.object({
    limit: z.coerce.number().int().min(1).max(100).default(20),
    cursor: z.string().max(200).optional(),
});

export const readingsQuery = z
    .object({ metric, ...range, bucket: z.enum(Object.keys(BUCKETS)).default("15m") })
    .refine(...ordered)
    .refine((q) => seconds(q) / BUCKETS[q.bucket] <= MAX_POINTS, {
        message: `quá ${MAX_POINTS} điểm, hãy chọn bucket lớn hơn`,
        path: ["bucket"],
    });

export const exportQuery = z
    .object({
        format: z.enum(["csv", "json"]),
        ...range,
        plotId: z.uuid().optional(),
        metric: metric.optional(),
    })
    .refine(...ordered);
