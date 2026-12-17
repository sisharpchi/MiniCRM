import { useInfiniteQuery, useQuery } from "@tanstack/react-query";
import { createContext, useContext } from "react";

export interface Identity {
  userId: string;
  displayName: string;
  email: string;
}
export interface Workspace {
  id: string;
  name: string;
  role: "owner" | "member";
  zone: string;
  currency: string;
  aiEnabled: boolean;
  version: number;
}
export interface Member {
  userId: string;
  displayName: string;
  role: Workspace["role"];
}
export type Page<T> = { items: T[]; nextCursor: string | null };
export const Scope = createContext<{
  workspace: Workspace;
  identity: Identity;
} | null>(null);
export function useScope() {
  const scope = useContext(Scope);
  if (!scope) throw new Error("Workspace missing");
  return {
    ...scope,
    path: "/api/workspaces/" + encodeURIComponent(scope.workspace.id),
  };
}

export class Problem extends Error {
  constructor(
    readonly status: number,
    readonly code: string,
  ) {
    super(code);
  }
}

export async function request<T>(
  path: string,
  options: RequestInit = {},
): Promise<T> {
  const response = await fetch(path, {
    cache: "no-store",
    credentials: "same-origin",
    ...options,
  });
  if (!response.ok) {
    const data = await response.json().catch(() => null);
    throw new Problem(response.status, data?.code ?? "");
  }
  return response.status === 204 ? (undefined as T) : response.json();
}
type Method = "POST" | "PUT" | "PATCH" | "DELETE";
export async function write<T = void>(
  path: string,
  method: Method,
  body?: object,
  version?: number,
) {
  const { token } = await request<{ token: string }>("/api/auth/csrf");
  return request<T>(path, {
    method,
    headers: {
      "X-CSRF-TOKEN": token,
      ...(body && { "Content-Type": "application/json" }),
      ...(version !== undefined && { "If-Match": '"' + version + '"' }),
    },
    body: JSON.stringify(body),
  });
}
export function pagePath(path: string, cursor: string | null) {
  return cursor
    ? path +
        (path.includes("?") ? "&" : "?") +
        "cursor=" +
        encodeURIComponent(cursor)
    : path;
}
export async function directory<T>(path: string, signal: AbortSignal) {
  let next: string | null = null;
  const result: T[] = [];
  do {
    const page: Page<T> = await request<Page<T>>(pagePath(path, next), {
      signal,
    });
    result.push(...page.items);
    next = page.nextCursor;
  } while (next);
  return result;
}
export function useMembers() {
  const { path } = useScope();
  return useQuery({
    queryKey: [path, "members"],
    queryFn: ({ signal }) => directory<Member>(path + "/members", signal),
  });
}

export function useList<T, P extends Page<T> = Page<T>>(
  resource: string,
  refetchInterval?: number,
  enabled = true,
) {
  const { path } = useScope();
  const query = useInfiniteQuery({
    queryKey: [path, resource],
    initialPageParam: null as string | null,
    queryFn: ({ pageParam, signal }) =>
      request<P>(pagePath(path + resource, pageParam), { signal }),
    getNextPageParam: (page) => page.nextCursor,
    refetchInterval,
    enabled,
  });
  return {
    ...query,
    items: query.data?.pages.flatMap((page) => page.items) ?? [],
  };
}
