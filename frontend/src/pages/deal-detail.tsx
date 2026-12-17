import { useEffect, useRef } from "react";
import { ArrowLeft } from "lucide-react";
import { Link, useLocation, useNavigate, useParams } from "react-router-dom";
import { Failure, Loading } from "../components/ui/status";
import { useMembers, useScope } from "../lib/api";
import { useText } from "../lib/i18n";
import { useMoney } from "../lib/money";
import { useWorkspaceTime } from "../lib/time";
import { stageLabels, useDeal, useStages } from "../features/deals/api";
import { DealEditor } from "../features/deals/editor";
import { MoveSelect, useDealMovement } from "../features/deals/movement";
import { DealTasks } from "../features/tasks/lists";
import { TelegramConversation } from "../features/telegram/conversation";
import { AssistanceRequest } from "../features/assistance/request";

export function DealDetail() {
  const { dealId = "" } = useParams();
  return <DealPage key={dealId} id={dealId} />;
}

function DealPage({ id }: { id: string }) {
  const t = useText();
  const money = useMoney();
  const time = useWorkspaceTime();
  const { workspace } = useScope();
  const navigate = useNavigate();
  const location = useLocation();
  const heading = useRef<HTMLHeadingElement>(null);
  const base = "/w/" + encodeURIComponent(workspace.id);
  const from: unknown = location.state?.pipeline;
  const pipeline = typeof from === "string" && (from === base + "/pipeline" || from.startsWith(base + "/pipeline?"))
    ? from : base + "/pipeline";
  const detail = useDeal(id);
  const deal = detail.data;
  const stages = useStages();
  const stage = stages.data?.find(({ id }) => id === deal?.stageId);
  const members = useMembers();
  const movement = useDealMovement();
  const loaded = !!deal;

  useEffect(() => {
    if (loaded) heading.current?.focus();
  }, [loaded]);

  useEffect(() => {
    function escape(event: KeyboardEvent) {
      if (event.key === "Escape" && !event.defaultPrevented && !document.querySelector('[role="dialog"]'))
        navigate(pipeline, { state: { focusDealId: id } });
    }
    document.addEventListener("keydown", escape);
    return () => document.removeEventListener("keydown", escape);
  }, [id, navigate, pipeline]);

  return (
    <main className="max-w-5xl space-y-5">
      <Link to={pipeline} state={{ focusDealId: id }} className="inline-flex items-center gap-2 font-medium text-primary">
        <ArrowLeft size={16} aria-hidden />{t("Back to pipeline")}
      </Link>
      {detail.isPending ? <Loading /> : <Failure error={detail.error} retry={detail.refetch} />}
      {deal && !detail.error && (
        <>
          <header className="flex flex-wrap items-start justify-between gap-3">
            <div>
              <h1 ref={heading} tabIndex={-1}>{deal.title}</h1>
              <Link to={base + "/contacts/" + encodeURIComponent(deal.contact.id)} className="mt-2 inline-block text-sm font-medium text-primary hover:underline">
                {deal.contact.name}
              </Link>
            </div>
            {!deal.closedAt && <DealEditor deal={deal} />}
          </header>
          {movement.feedback}
          <section className="panel" aria-label={t("Deal details")}>
            <dl className="grid gap-4 sm:grid-cols-2 md:grid-cols-3">
              <Info label={t("Quote")} value={deal.value === null ? t("Unquoted") : money(deal.value)} />
              <Info label={t("Source")} value={t(deal.source === "telegram" ? "Telegram" : "Manual")} />
              <Info label={t("Assignee")} value={deal.assigneeId
                ? members.data?.find(({ userId }) => userId === deal.assigneeId)?.displayName ?? (members.isPending ? t("Loading…") : t("Former member"))
                : t("Unassigned")} />
              {stage && <Info label={t("Stage")} value={t(stageLabels[stage.key])} />}
              {deal.closedAt ? (
                <Info label={t("Closed at")} value={time.dateTime(deal.closedAt)} />
              ) : (
                <Info label={t("Next task")} value={deal.nextTask
                  ? deal.nextTask.title + " · " + time.dateTime(deal.nextTask.dueAt) : t("No follow-up")} />
              )}
              {deal.lossReason && <Info label={t("Loss reason")} value={deal.lossReason} />}
            </dl>
            <Failure error={stages.error} retry={stages.refetch} />
            <Failure error={members.error} retry={members.refetch} />
            {stages.data && !deal.closedAt &&
              <div className="max-w-xs"><MoveSelect deal={deal} stages={stages.data}
                disabled={movement.pending} move={movement.move} /></div>}
          </section>
          <DealTasks deal={deal} />
          {deal.source === "telegram" && (
            <TelegramConversation dealId={deal.id} canReply={deal.replyEligible} draftSuggestion={(current, apply) =>
              <AssistanceRequest kind="draft" dealId={deal.id} current={current} apply={apply} />} />
          )}
        </>
      )}
    </main>
  );
}

function Info({ label, value }: { label: string; value: string }) {
  return <div><dt className="text-sm text-secondary">{label}</dt><dd className="mt-1 font-medium">{value}</dd></div>;
}
