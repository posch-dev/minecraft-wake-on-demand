import { useLoaded } from "./worlds";

// one way to join, from GET /api/invite: where it works and what to type into Add Server; no address = problem says why
export interface InviteAddress {
  label: string;
  address?: string;
  public_ip?: boolean;
  problem?: string;
}

// the addresses to hand out; null while loading
export function useInvite() {
  const { data, error } = useLoaded<InviteAddress[]>("/invite");
  return data ?? (error ? [] : null);
}
