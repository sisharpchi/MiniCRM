import { useQuery } from "@tanstack/react-query";
import { ChevronRight } from "lucide-react";
import { Link, useSearchParams } from "react-router-dom";
import { Button } from "../components/ui/button";
import { Failure, Loading, More } from "../components/ui/status";
import {
  dealPath,
  stageLabels,
  useStages,
  type Deal,
  type DealList,
} from "../features/deals/api";
import { TaskQueue, AssigneeFilter } from "../features/tasks/lists";
import { request, useList, useScope } from "../lib/api";
import { useText } from "../lib/i18n";
import { useMoney } from "../lib/money";
import { useWorkspaceTime } from "../lib/time";

interface Dashboard {
  asOf: string;
  zone: string;
  stageCounts: Record<keyof typeof stageLabels, number>;
  openCount: number;
  openValue: string;
  unquotedCount: number;
  wonCount: number;
  wonValue: string;
  missingFollowUpCount: number;
  overdueCount: number;
  todayCount: number;
  upcomingCount: number;
}

export function Today() {
  const t = useText();
  const money = useMoney();
  const time = useWorkspaceTime();
  const { path, workspace } = useScope();
  const stages = useStages();
  const [params, setParams] = useSearchParams();
  const assigneeId = params.get("assigneeId") ?? "";
  const assignee = assigneeId
    ? "?assigneeId=" + encodeURIComponent(assigneeId)
    : "";
  const resource = "/dashboard" + assignee;
  const dashboard = useQuery({
    queryKey: [path, resource],
    queryFn: ({ signal }) => request<Dashboard>(path + resource, { signal }),
  });
  const snapshot = dashboard.data;
  const base = "/w/" + encodeURIComponent(workspace.id);
  function pipeline(filters: Record<string, string>) {
    const query = new URLSearchParams({
      ...filters,
      ...(assigneeId && { assigneeId }),
    });
    return base + "/pipeline?" + query;
  }
  return (
    <main className="max-w-6xl space-y-5">
      <header className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1>{t("Today")}</h1>
          {snapshot && (
            <p>
              {t("As of")}{" "}
              <time dateTime={snapshot.asOf}>
                {time.dateTime(snapshot.asOf)}
              </time>{" "}
              · {snapshot.zone}
            </p>
          )}
        </div>
        <Button asChild variant="outline">
          <Link to={base + "/tasks" + assignee}>
            {t("All tasks")}
            <ChevronRight aria-hidden />
          </Link>
        </Button>
      </header>
      <div className="max-w-xs">
        <AssigneeFilter
          value={assigneeId}
          change={(value) => {
            setParams(value ? { assigneeId: value } : {}, { replace: true });
          }}
        />
      </div>
      {dashboard.isPending ? (
        <Loading />
      ) : (
        <Failure error={dashboard.error} retry={dashboard.refetch} />
      )}
      {snapshot && !dashboard.error && (
        <>
          <div className="grid gap-3 sm:grid-cols-2">
            <section className="panel" aria-label={t("Open deals")}>
              <h2>
                {t("Open deals")}{" "}
                <span className="text-secondary">{snapshot.openCount}</span>
              </h2>
              <p className="text-2xl font-semibold">
                {money(snapshot.openValue)}
              </p>
              <p className="text-secondary">
                {t("Unquoted")}: {snapshot.unquotedCount}
              </p>
            </section>
            <section className="panel" aria-label={t("Won deals")}>
              <h2>
                {t("Won deals")}{" "}
                <span className="text-secondary">{snapshot.wonCount}</span>
              </h2>
              <p className="text-2xl font-semibold">
                {money(snapshot.wonValue)}
              </p>
            </section>
          </div>
          {stages.isPending ? (
            <Loading />
          ) : (
            <Failure error={stages.error} retry={stages.refetch} />
          )}
          {stages.data && (
            <ul className="flex flex-wrap gap-2">
              {[...stages.data]
                .sort((a, b) => a.sortOrder - b.sortOrder)
                .map(({ id, key }) => (
                  <li key={id}>
                    <Link
                      className="inline-flex min-h-10 items-center gap-2 rounded-lg border bg-white px-3 font-medium hover:text-primary"
                      to={pipeline({ stageId: id })}
                    >
                      {t(stageLabels[key])}
                      <span className="text-secondary">
                        {snapshot.stageCounts[key]}
                      </span>
                    </Link>
                  </li>
                ))}
            </ul>
          )}
          <div className="grid items-start gap-3 md:grid-cols-2">
            <TaskQueue
              bucket="overdue"
              assigneeId={assigneeId}
              count={snapshot.overdueCount}
            />
            <TaskQueue
              bucket="today"
              assigneeId={assigneeId}
              count={snapshot.todayCount}
            />
            <TaskQueue
              bucket="upcoming"
              assigneeId={assigneeId}
              count={snapshot.upcomingCount}
            />
            <MissingFollowUp
              assigneeId={assigneeId}
              count={snapshot.missingFollowUpCount}
              link={pipeline({ followUp: "missing" })}
            />
          </div>
        </>
      )}
    </main>
  );
}

function MissingFollowUp({
  assigneeId,
  count,
  link,
}: {
  assigneeId: string;
  count: number;
  link: string;
}) {
  const t = useText();
  const { workspace } = useScope();
  const filters = new URLSearchParams({
    followUp: "missing",
    ...(assigneeId && { assigneeId }),
  });
  const deals = useList<Deal, DealList>("/deals?" + filters);
  return (
    <section aria-label={t("Missing follow-up")} className="panel">
      <h2>
        <Link
          to={link}
          className="inline-flex items-center gap-2 hover:text-primary hover:underline"
        >
          {t("Missing follow-up")}{" "}
          <span className="rounded-md bg-muted px-2 text-sm text-secondary">
            {count}
          </span>
        </Link>
      </h2>
      {deals.isPending ? (
        <Loading />
      ) : (
        <Failure error={deals.error} retry={deals.refetch} />
      )}
      {deals.data && !deals.items.length && (
        <p className="text-secondary">{t("No deals")}</p>
      )}
      {deals.items.length > 0 && (
        <ul className="divide-y">
          {deals.items.map((deal) => (
            <li key={deal.id} className="py-3">
              <Link
                className="block font-semibold text-primary hover:underline"
                to={
                  "/w/" + encodeURIComponent(workspace.id) + dealPath(deal.id)
                }
              >
                {deal.title}
              </Link>
              <span className="text-secondary">{deal.contact.name}</span>
            </li>
          ))}
        </ul>
      )}
      <More query={deals} />
    </section>
  );
}
