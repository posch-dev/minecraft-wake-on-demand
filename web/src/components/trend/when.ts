import { clock, dayLabel, full } from "@/lib/format";

export const exact = full;

export const bucketName = (ms: number, bucketSeconds: number) => (bucketSeconds < 86400 ? clock : dayLabel)(ms);
