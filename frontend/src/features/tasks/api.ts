import type { QueryClient } from "@tanstack/react-query";

export const bucketLabels = {
  overdue: "Overdue",
  today: "Due today",
  upcoming: "Upcoming",
  later: "Later",
} as const;
export const stateLabels = {
  pending: "Pending",
  completed: "Completed",
  cancelled: "Cancelled",
} as const;
export type Bucket = keyof typeof bucketLabels;
export type TaskState = keyof typeof stateLabels;

export interface Task {
  id: string;
  title: string;
  dueAt: string;
  dealId: string | null;
  dealTitle: string | null;
  assigneeId: string | null;
  bucket: Bucket | null;
  state: TaskState;
  version: number;
  createdAt: string;
  completedAt: string | null;
  cancelledAt: string | null;
}

export function tasksPath(filters: {
  dealId?: string;
  state?: TaskState;
  bucket?: Bucket;
  assigneeId?: string;
}) {
  const params = new URLSearchParams();
  Object.entries(filters).forEach(([key, value]) => {
    if (value) params.set(key, value);
  });
  return "/tasks" + (params.size ? "?" + params : "");
}

export function refreshTasks(client: QueryClient, path: string) {
  return client.invalidateQueries({
    queryKey: [path],
    predicate: ({ queryKey }) => {
      const resource = queryKey[1];
      return (
        typeof resource === "string" &&
        ["/tasks", "/deals", "/dashboard"].some(
          (key) =>
            resource === key ||
            resource.startsWith(key + "?") ||
            resource.startsWith(key + "/"),
        )
      );
    },
  });
}
