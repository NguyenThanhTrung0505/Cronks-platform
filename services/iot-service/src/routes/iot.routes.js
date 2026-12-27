import { Router } from "express";

export function createIotRouter(controller) {
    const router = Router();
    router.get("/physical-plots", controller.listPhysicalPlots);
    router.get("/plots/:plotId/latest", controller.latest);
    router.get("/plots/:plotId/readings", controller.readings);
    router.get("/export", controller.export);
    return router;
}
