import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Link } from "react-router-dom";
import { Check, Clock3 } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Modal } from "../../components/ui/dialog";
import { Failure, Loading, More } from "../../components/ui/status";
import { useList, useMembers, useScope, write } from "../../lib/api";
import { useText } from "../../lib/i18n";
import { useWorkspaceTime } from "../../lib/time";
import { dealPath, type Deal } from "../deals/api";
import {
  bucketLabels,
  refreshTasks,
  stateLabels,
  tasksPath,
  type Bucket,
  type Task,
  type TaskState,
} from "./api";
import { TaskEditor } from "./editor";

export function AssigneeFilter({
  value,
  change,
}: {
  value: string;
  change: (value: string) => void;
}) {
  const t = useText();
  const members = useMembers();
  return (
    <div className="min-w-36 space-y-1">
      <label>
        {t("Assignee")}
        <select
          aria-label={t("Assignee")}
          value={value}
          onChange={(event) => change(event.target.value)}
        >
          <option value="">{t("All assignees")}</option>
          <option value="unassigned">{t("Unassigned")}</option>
          {members.data?.map(({ userId, displayName }) => (
            <option key={userId} value={userId}>
              {displayName}
            </option>
          ))}
          {value &&
            value !== "unassigned" &&
            !members.data?.some(({ userId }) => userId === value) && (
              <option value={value}>
                {members.isPending ? t("Loading…") : t("Former member")}
              </option>
            )}
        </select>
      </label>
      <Failure error={members.error} retry={members.refetch} />
    </div>
  );
}

export function TaskQueue({
  bucket,
  assigneeId,
  count,
}: {
  bucket: Bucket;
  assigneeId?: string;
  count?: number;
}) {
  const t = useText();
  const label = t(bucketLabels[bucket]);
  return (
    <section className="panel" aria-label={label}>
      <h2 className={bucket === "overdue" ? "text-danger" : undefined}>
        <Clock3
          aria-hidden
          className={bucket === "overdue" ? "text-danger!" : undefined}
        />
        {label}{" "}
        {count !== undefined && (
          <span className="rounded-md bg-muted px-2 text-sm text-secondary">
            {count}
          </span>
        )}
      </h2>
      <TaskList filters={{ state: "pending", bucket, assigneeId }} />
    </section>
  );
}

export function DealTasks({ deal }: { deal: Deal }) {
  const t = useText();
  return (
    <section className="panel" aria-label={t("Tasks")}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2>{t("Tasks")}</h2>
        {!deal.closedAt && <TaskEditor deal={deal} />}
      </div>
      <TaskList filters={{ dealId: deal.id }} hideDeal />
    </section>
  );
}

export function TaskList({
  filters,
  hideDeal,
}: {
  filters: Parameters<typeof tasksPath>[0];
  hideDeal?: boolean;
}) {
  const t = useText();
  const query = useList<Task>(tasksPath(filters));
  const members = useMembers();
  const [announcement, setAnnouncement] = useState("");
  if (query.isPending) return <Loading />;
  if (query.error) return <Failure error={query.error} retry={query.refetch} />;
  return (
    <>
      <p role="status" className="sr-only">
        {announcement}
      </p>
      {!query.items.length && <p className="text-secondary">{t("No tasks")}</p>}
      {!!query.items.length && (
        <ul className="divide-y">
          {query.items.map((task) => (
            <li key={task.id}>
              <TaskRow
                task={task}
                hideDeal={hideDeal}
                assigneeName={
                  task.assigneeId
                    ? (members.data?.find(
                        ({ userId }) => userId === task.assigneeId,
                      )?.displayName ??
                      (members.isPending
                        ? t("Loading…")
                        : members.error
                          ? "—"
                          : t("Former member")))
                    : t("Unassigned")
                }
                announce={setAnnouncement}
              />
            </li>
          ))}
        </ul>
      )}
      <More query={query} />
    </>
  );
}

function TaskRow({
  task,
  assigneeName,
  hideDeal,
  announce,
}: {
  task: Task;
  assigneeName: string;
  hideDeal?: boolean;
  announce: (text: string) => void;
}) {
  const t = useText();
  const time = useWorkspaceTime();
  const { path, workspace } = useScope();
  const client = useQueryClient();
  const [open, setOpen] = useState(false);
  const finish = useMutation({
    mutationFn: (state: Exclude<TaskState, "pending">) =>
      write<Task>(path + "/tasks/" + encodeURIComponent(task.id), "PATCH", {
        version: task.version,
        state,
      }),
    onSuccess: async (saved) => {
      setOpen(false);
      announce(
        t(saved.state === "completed" ? "Task completed" : "Task cancelled") +
          ": " +
          saved.title,
      );
      await refreshTasks(client, path);
    },
    onError: async () => {
      await refreshTasks(client, path);
    },
  });
  const terminal = task.completedAt ?? task.cancelledAt;
  return (
    <article className="grid gap-2 py-3">
      <h3 className="font-semibold">{task.title}</h3>
      <div className="flex flex-wrap gap-x-3 gap-y-1 text-xs text-secondary">
        <time
          dateTime={task.dueAt}
          className={task.bucket === "overdue" ? "text-danger" : undefined}
        >
          {time.dateTime(task.dueAt)}
        </time>
        <span>{assigneeName}</span>
        {!hideDeal && task.dealId && (
          <Link
            className="font-medium text-primary hover:underline"
            to={
              "/w/" + encodeURIComponent(workspace.id) + dealPath(task.dealId)
            }
          >
            {task.dealTitle}
          </Link>
        )}
        {(terminal || (hideDeal && task.bucket)) && (
          <span className="rounded bg-muted px-1.5">
            <span>
              {task.bucket
                ? t(bucketLabels[task.bucket])
                : t(stateLabels[task.state])}
            </span>
            {terminal && (
              <>
                {" · "}
                <time dateTime={terminal}>{time.dateTime(terminal)}</time>
              </>
            )}
          </span>
        )}
      </div>
      {task.state === "pending" && (
        <div className="flex flex-wrap items-center gap-1.5">
          <Button
            type="button"
            variant="ghost"
            disabled={finish.isPending}
            onClick={() => finish.mutate("completed")}
          >
            <Check aria-hidden />
            {t("Complete")}
          </Button>
          <TaskEditor task={task} />
          <Modal
            trigger={
              <Button type="button" variant="ghost" disabled={finish.isPending}>
                {t("Cancel task")}
              </Button>
            }
            title={t("Cancel this task?")}
            open={open}
            onOpenChange={(show) => {
              if (!finish.isPending) {
                finish.reset();
                setOpen(show);
              }
            }}
          >
            <p>{task.title}</p>
            <Failure error={finish.error} />
            <div className="flex flex-wrap justify-end gap-2">
              <Button
                type="button"
                variant="outline"
                disabled={finish.isPending}
                onClick={() => setOpen(false)}
              >
                {t("Cancel")}
              </Button>
              <Button
                type="button"
                variant="destructive"
                disabled={finish.isPending}
                onClick={() => finish.mutate("cancelled")}
              >
                {t("Cancel task")}
              </Button>
            </div>
          </Modal>
        </div>
      )}
      {!open && <Failure error={finish.error} />}
    </article>
  );
}
