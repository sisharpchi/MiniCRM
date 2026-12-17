import { useEffect, useRef, useState, useSyncExternalStore } from "react";
import { Link, useLocation, useSearchParams } from "react-router-dom";
import { Check, Circle, CircleCheck, CircleX, Clock3, Columns3, List, Minus, Search, Send, X } from "lucide-react";
import { Button } from "../components/ui/button";
import { Failure, Loading, More } from "../components/ui/status";
import { useList, useScope } from "../lib/api";
import { useText } from "../lib/i18n";
import { cents, decimalAmount, useMoney } from "../lib/money";
import { useWorkspaceTime } from "../lib/time";
import { dealPath, stageLabels, useStages, type Deal, type DealList, type Stage, type StageCount } from "../features/deals/api";
import { DealEditor } from "../features/deals/editor";
import { MoveSelect, useDealMovement } from "../features/deals/movement";
import { AssigneeFilter } from "../features/tasks/lists";

const laneStyle = {
  new: { bg: "bg-[#ebf2f8]", color: "text-[#216daa]", icon: Circle },
  contacted: { bg: "bg-[#f1effa]", color: "text-[#7153a9]", icon: Clock3 },
  negotiation: { bg: "bg-[#f8f2e5]", color: "text-[#8a5d09]", icon: Clock3 },
  won: { bg: "bg-[#e7f4ee]", color: "text-primary", icon: CircleCheck },
  lost: { bg: "bg-[#f4eff0]", color: "text-danger", icon: CircleX },
};
const followUps = {
  overdue: "Overdue",
  today: "Today",
  missing: "No follow-up",
} as const;

const mobile = () => window.matchMedia("(max-width: 639px)");
function subscribe(listener: () => void) {
  const query = mobile();
  query.addEventListener("change", listener);
  return () => query.removeEventListener("change", listener);
}

export function Pipeline() {
  const t = useText();
  const money = useMoney();
  const [filters, setFilters] = useSearchParams();
  const narrow = useSyncExternalStore(subscribe, () => mobile().matches);
  const list = (filters.get("view") ?? (narrow ? "list" : "board")) === "list";
  const [search, setSearch] = useState("");
  const contactId = filters.get("contactId") ?? "";
  const stageFilter = filters.get("stageId") ?? "";
  const source = filters.get("source") ?? "";
  const followUp = filters.get("followUp") ?? "";
  const assigneeId = filters.get("assigneeId") ?? "";
  const params = new URLSearchParams();
  if (search.trim()) params.set("q", search.trim());
  if (source) params.set("source", source);
  if (followUp) params.set("followUp", followUp);
  if (contactId) params.set("contactId", contactId);
  if (stageFilter) params.set("stageId", stageFilter);
  if (assigneeId) params.set("assigneeId", assigneeId);
  const resource = "/deals" + (params.size ? "?" + params : "");
  const deals = useList<Deal, DealList>(resource);
  const stages = useStages();
  const stageList = [...(stages.data ?? [])].sort((a, b) => a.sortOrder - b.sortOrder);
  const stageCounts = deals.data?.pages[0]?.stageCounts ?? [];
  const openStages = new Set(stageList.filter(({ outcome }) => outcome === "open").map(({ id }) => id));
  const totals = stageCounts.filter(({ stageId }) => openStages.has(stageId)).reduce((sum, count) => ({
    count: sum.count + count.count,
    knownValue: sum.knownValue + cents(count.knownValue),
    unquotedCount: sum.unquotedCount + count.unquotedCount,
  }), { count: 0, knownValue: 0n, unquotedCount: 0 });
  const movement = useDealMovement();
  const dragged = useRef<Deal | null>(null);
  const [over, setOver] = useState("");

  function filter(key: string, value: string) {
    setFilters((previous) => {
      const next = new URLSearchParams(previous);
      if (value) next.set(key, value);
      else next.delete(key);
      return next;
    }, { replace: true });
  }

  return (
    <main className="space-y-5">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1>{t("Pipeline")}</h1>
          {deals.data && stages.data && <p>{t("Open deals")}: {totals.count}
            {" · "}{money(decimalAmount(totals.knownValue))}
            {" · "}{t("Unquoted")}: {totals.unquotedCount}</p>}
        </div>
        <DealEditor />
      </header>
      <div className="flex flex-wrap items-center gap-2.5">
        <label className="relative w-full sm:w-66">
          <Search aria-hidden className="absolute top-3 left-3 size-4 text-secondary" />
          <input type="search" aria-label={t("Search deals or contacts")} placeholder={t("Search deals or contacts")}
            className="pl-9" maxLength={200} value={search} onChange={(event) => setSearch(event.target.value)} />
        </label>
        <select aria-label={t("Source")} className="w-auto grow sm:grow-0" value={source} onChange={(event) => filter("source", event.target.value)}>
          <option value="">{t("All sources")}</option>
          <option value="manual">{t("Manual")}</option>
          <option value="telegram">{t("Telegram")}</option>
        </select>
        <select aria-label={t("Follow-up")} className="w-auto grow sm:grow-0" value={followUp} onChange={(event) => filter("followUp", event.target.value)}>
          <option value="">{t("All follow-ups")}</option>
          {Object.entries(followUps).map(([key, label]) => <option key={key} value={key}>{t(label)}</option>)}
        </select>
        {stages.data && stageFilter && (
          <select aria-label={t("Stage")} className="w-auto grow sm:grow-0" value={stageFilter}
            onChange={(event) => filter("stageId", event.target.value)}>
            <option value="">{t("All stages")}</option>
            {stageList.map((stage) => <option key={stage.id} value={stage.id}>{t(stageLabels[stage.key])}</option>)}
          </select>
        )}
        {assigneeId && <AssigneeFilter value={assigneeId} change={(value) => filter("assigneeId", value)} />}
        <div className="flex w-fit gap-0.5 rounded-lg border p-0.5 sm:ml-auto">
          <Button variant={list ? "ghost" : "outline"} aria-pressed={!list} onClick={() => filter("view", "board")}>
            <Columns3 aria-hidden /> {t("Board")}
          </Button>
          <Button variant={list ? "outline" : "ghost"} aria-pressed={list} onClick={() => filter("view", "list")}>
            <List aria-hidden /> {t("List")}
          </Button>
        </div>
      </div>
      {movement.feedback}
      {stages.isPending || deals.isPending ? <Loading /> : (
        <>
          <Failure error={stages.error} retry={stages.refetch} />
          <Failure error={deals.error} retry={deals.refetch} />
        </>
      )}
      {stages.data && deals.data && !deals.error && (
        <div className={list ? "space-y-3" : "pipeline-scroll overflow-x-auto pb-3"} data-testid="pipeline-lanes">
          <div className={list ? "space-y-3" : "grid w-full grid-flow-col auto-cols-[minmax(208px,1fr)] gap-3"}>
            {stageList.filter(({ id }) => !stageFilter || id === stageFilter).map((stage) => {
              const laneParams = new URLSearchParams(params);
              laneParams.set("stageId", stage.id);
              return (
                <Lane key={stage.id} stage={stage} stages={stageList} resource={"/deals?" + laneParams}
                  stats={stageCounts.find(({ stageId }) => stageId === stage.id)} list={list}
                  movement={movement} over={over === stage.id}
                  onDragStart={(deal) => { dragged.current = deal; }}
                  onDragEnd={() => { dragged.current = null; setOver(""); }}
                  onDragOver={() => {
                    if (!dragged.current || dragged.current.stageId === stage.id || movement.pending) return false;
                    setOver(stage.id);
                    return true;
                  }}
                  onDragLeave={() => setOver((current) => current === stage.id ? "" : current)}
                  onDrop={() => {
                    if (dragged.current) movement.move(dragged.current, stage);
                    dragged.current = null;
                    setOver("");
                  }} />
              );
            })}
          </div>
        </div>
      )}
    </main>
  );
}

function Lane({
  stage, stages, resource, stats, list, movement, over, onDragStart, onDragEnd, onDragOver, onDragLeave, onDrop,
}: {
  stage: Stage;
  stages: Stage[];
  resource: string;
  stats?: StageCount;
  list: boolean;
  movement: ReturnType<typeof useDealMovement>;
  over: boolean;
  onDragStart: (deal: Deal) => void;
  onDragEnd: () => void;
  onDragOver: () => boolean;
  onDragLeave: () => void;
  onDrop: () => void;
}) {
  const t = useText();
  const money = useMoney();
  const { workspace } = useScope();
  const location = useLocation();
  const lane = useList<Deal, DealList>(resource);
  const focused = useRef(false);
  useEffect(() => {
    const id: unknown = location.state?.focusDealId;
    if (!focused.current && typeof id === "string" && lane.items.some((deal) => deal.id === id)) {
      focused.current = true;
      document.querySelector<HTMLElement>("[data-deal-link=" + CSS.escape(id) + "]")?.focus();
    }
  }, [lane.items, location.state]);
  const style = laneStyle[stage.key];
  return (
    <section aria-label={t(stageLabels[stage.key])}
      className={"space-y-2 rounded-xl border border-transparent p-2.5 " + style.bg +
        (over ? " border-primary! outline outline-primary" : "") + (list ? "" : " min-h-52")}
      onDragOver={(event) => { if (onDragOver()) { event.preventDefault(); event.dataTransfer.dropEffect = "move"; } }}
      onDragLeave={(event) => {
        if (!event.currentTarget.contains(event.relatedTarget as Node | null)) onDragLeave();
      }}
      onDrop={(event) => { event.preventDefault(); onDrop(); }}>
      <header className="space-y-1 px-1.5 pt-1 pb-2">
        <div className="flex items-center gap-2">
          <style.icon aria-hidden className={"size-4 shrink-0 " + style.color} />
          <h2 className="text-base">{t(stageLabels[stage.key])}</h2>
          {stats && <span className="rounded border bg-white/80 px-1.5 text-xs text-secondary">{stats.count}</span>}
        </div>
        {stats && <small>{money(stats.knownValue)}{stats.unquotedCount > 0 && " · " + t("Unquoted") + ": " + stats.unquotedCount}</small>}
      </header>
      {lane.isPending ? <Loading /> : <Failure error={lane.error} retry={lane.refetch} />}
      {!lane.isPending && !lane.error && !lane.items.length && <p className="px-1.5 py-2 text-secondary">{t("No deals")}</p>}
      <ul className="grid gap-2">
        {lane.items.map((deal) => (
          <li key={deal.id} className="grid gap-3 rounded-xl border border-[#e3ebeb] bg-white p-3 shadow-xs">
            <div draggable={!list && !deal.closedAt && !movement.pending}
              className={!list && !deal.closedAt ? "cursor-grab active:cursor-grabbing" : undefined}
              onDragStart={(event) => {
                if (list || deal.closedAt || movement.pending) { event.preventDefault(); return; }
                event.dataTransfer.setData("text/plain", deal.id);
                event.dataTransfer.effectAllowed = "move";
                onDragStart(deal);
              }} onDragEnd={onDragEnd}>
              <div className="mb-3 flex items-center gap-2.5">
                <span className="avatar size-8" aria-hidden>
                  {deal.contact.name.split(/\s+/).slice(0, 2).map((word) => word[0]).join("").toUpperCase()}
                </span>
                <span className="font-medium">{deal.contact.name}</span>
                {deal.source === "telegram" && <span className="ml-auto flex size-5 shrink-0 items-center justify-center rounded-full bg-[#1976a9] text-white">
                  <Send aria-hidden className="size-3" /><span className="sr-only">{t("Telegram")}</span>
                </span>}
              </div>
              <Link data-deal-link={deal.id} className="inline-block text-[15px] font-semibold hover:text-primary hover:underline"
                to={"/w/" + encodeURIComponent(workspace.id) + dealPath(deal.id)}
                state={{ pipeline: location.pathname + location.search }}>{deal.title}</Link>
              <p className="mt-0.5 font-medium text-secondary">{deal.value === null ? t("Unquoted") : money(deal.value)}</p>
            </div>
            <CardStatus deal={deal} stage={stage} />
            <MoveSelect deal={deal} stages={stages} disabled={movement.pending} move={movement.move} />
          </li>
        ))}
      </ul>
      <More query={lane} />
    </section>
  );
}

function CardStatus({ deal, stage }: { deal: Deal; stage: Stage }) {
  const t = useText();
  const time = useWorkspaceTime();
  const now = new Date();
  const task = deal.nextTask;
  const overdue = task && new Date(task.dueAt) < now;
  let Icon = Minus;
  let label: string = t("No follow-up");
  let color = "text-secondary";
  if (stage.outcome === "won" || stage.outcome === "lost") {
    Icon = stage.outcome === "won" ? Check : X;
    label = t(stageLabels[stage.key]);
    color = laneStyle[stage.key].color;
  } else if (task) {
    Icon = Clock3;
    color = overdue ? "text-danger" : "text-secondary";
    label = overdue ? t("Overdue") + " · " + time.dateTime(task.dueAt)
      : time.isToday(task.dueAt, now) ? t("Today") + " · " + time.time(task.dueAt)
      : time.dateTime(task.dueAt);
  }
  return <p className={"flex items-center gap-2 border-t pt-2.5 text-xs " + color}>
    <Icon aria-hidden className="size-3.5 shrink-0" />{label}
  </p>;
}
