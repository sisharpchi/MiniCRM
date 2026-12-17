import { useSearchParams } from "react-router-dom";
import { TaskEditor } from "../features/tasks/editor";
import { AssigneeFilter, TaskList, TaskQueue } from "../features/tasks/lists";
import {
  bucketLabels,
  stateLabels,
  type Bucket,
  type TaskState,
} from "../features/tasks/api";
import { useText } from "../lib/i18n";
import { useWorkspaceTime } from "../lib/time";

export function Tasks() {
  const t = useText();
  const { zone } = useWorkspaceTime();
  const [params, setParams] = useSearchParams();
  const assigneeId = params.get("assigneeId") ?? "";
  const stateParam = params.get("state") ?? "";
  const state = Object.hasOwn(stateLabels, stateParam)
    ? (stateParam as TaskState)
    : "pending";
  const bucketParam = params.get("bucket") ?? "";
  const buckets = Object.keys(bucketLabels) as Bucket[];
  const bucket = buckets.find((item) => item === bucketParam);

  function filter(name: string, value: string) {
    setParams(
      (previous) => {
        const next = new URLSearchParams(previous);
        if (value) next.set(name, value);
        else next.delete(name);
        if (name === "state" && value !== "pending") next.delete("bucket");
        return next;
      },
      { replace: true },
    );
  }

  return (
    <main className="max-w-5xl space-y-5">
      <header className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1>{t("Tasks")}</h1>
          <p>{zone}</p>
        </div>
        <TaskEditor />
      </header>
      <div className="flex flex-wrap items-start gap-3">
        <AssigneeFilter
          value={assigneeId}
          change={(value) => filter("assigneeId", value)}
        />
        <label className="min-w-35">
          {t("Task status")}
          <select
            aria-label={t("Task status")}
            value={state}
            onChange={(event) => filter("state", event.target.value)}
          >
            {Object.entries(stateLabels).map(([key, label]) => (
              <option key={key} value={key}>
                {t(label)}
              </option>
            ))}
          </select>
        </label>
        {state === "pending" && (
          <label className="min-w-35">
            {t("Due bucket")}
            <select
              aria-label={t("Due bucket")}
              value={bucket ?? ""}
              onChange={(event) => filter("bucket", event.target.value)}
            >
              <option value="">{t("All due times")}</option>
              {Object.entries(bucketLabels).map(([key, label]) => (
                <option key={key} value={key}>
                  {t(label)}
                </option>
              ))}
            </select>
          </label>
        )}
      </div>
      {state === "pending" ? (
        <div className="grid items-start gap-3 md:grid-cols-2">
          {(bucket ? [bucket] : buckets).map((item) => (
            <TaskQueue key={item} bucket={item} assigneeId={assigneeId} />
          ))}
        </div>
      ) : (
        <section className="panel" aria-label={t(stateLabels[state])}>
          <h2>{t(stateLabels[state])}</h2>
          <TaskList filters={{ state, assigneeId }} />
        </section>
      )}
    </main>
  );
}
