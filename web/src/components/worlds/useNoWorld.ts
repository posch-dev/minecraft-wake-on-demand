import { useDashboard } from "@/lib/live";

// true only when the server says so: while loading or unreadable nothing is claimed
export const useNoWorld = () => useDashboard().view?.status?.no_world === true;
