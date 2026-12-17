import { useQuery, type QueryClient } from "@tanstack/react-query";
import { request, useScope, type Page } from "../../lib/api";

export const stageLabels = {
  new: "New",
  contacted: "Contacted",
  negotiation: "Negotiation",
  won: "Won",
  lost: "Lost",
} as const;

export interface Stage {
  id: string;
  key: keyof typeof stageLabels;
  sortOrder: number;
  outcome: "open" | "won" | "lost";
}

export interface Deal {
  id: string;
  title: string;
  contact: { id: string; name: string };
  value: string | null;
  assigneeId: string | null;
  stageId: string;
  source: "manual" | "telegram";
  nextTask: { id: string; title: string; dueAt: string } | null;
  pendingTaskCount: number;
  closedAt: string | null;
  lossReason: string | null;
  updatedAt: string;
  version: number;
  replyEligible: boolean;
}

export interface StageCount {
  stageId: string;
  count: number;
  knownValue: string;
  unquotedCount: number;
}

export type DealList = Page<Deal> & { stageCounts: StageCount[] };

export function useStages() {
  const { path } = useScope();
  return useQuery({
    queryKey: [path, "/stages"],
    queryFn: ({ signal }) => request<Stage[]>(path + "/stages", { signal }),
    staleTime: Infinity,
  });
}

export function dealPath(id: string) {
  return "/deals/" + encodeURIComponent(id);
}

export function useDeal(id: string) {
  const { path } = useScope();
  const resource = dealPath(id);
  return useQuery({
    queryKey: [path, resource],
    queryFn: ({ signal }) => request<Deal>(path + resource, { signal }),
  });
}

export async function refreshDeals(client: QueryClient, path: string, saved?: Deal) {
  if (saved) {
    await client.cancelQueries({ queryKey: [path, dealPath(saved.id)], exact: true });
    client.setQueryData([path, dealPath(saved.id)], saved);
  }
  await client.invalidateQueries({
    queryKey: [path],
    predicate: ({ queryKey }) => {
      const resource = queryKey[1];
      return typeof resource === "string" && (
        resource === "/deals" || resource.startsWith("/deals?") ||
        (resource.startsWith("/deals/") && !saved) ||
        resource === "/dashboard" || resource.startsWith("/dashboard?") ||
        ((!saved || saved.closedAt !== null) && (resource === "/tasks" || resource.startsWith("/tasks?")))
      );
    },
  });
}
