import { useRef, useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import * as Dialog from "@radix-ui/react-dialog";
import { Button } from "../../components/ui/button";
import { Failure, Loading } from "../../components/ui/status";
import { Problem, useScope, write } from "../../lib/api";
import { useText } from "../../lib/i18n";
import { useMoney } from "../../lib/money";
import { dealPath, refreshDeals, stageLabels, useDeal, type Deal, type Stage } from "./api";

type MoveRequest = { deal: Deal; stage: Stage; lossReason?: string };

export function useDealMovement() {
  const t = useText();
  const { path } = useScope();
  const client = useQueryClient();
  const trigger = useRef<HTMLElement | null>(null);
  const [confirmation, setConfirmation] = useState<MoveRequest | null>(null);
  const [priceRequired, setPriceRequired] = useState(false);
  const [announcement, setAnnouncement] = useState("");
  const send = useMutation({
    mutationFn: ({ deal, stage, lossReason }: MoveRequest) =>
      write<{ deal: Deal; cancelledTaskCount: number }>(path + dealPath(deal.id) + "/stage", "PATCH", {
        stageId: stage.id,
        version: deal.version,
        ...(stage.outcome !== "open" && { confirmClose: true }),
        ...(stage.outcome === "lost" && lossReason?.trim() && { lossReason: lossReason.trim() }),
      }),
    onSuccess: async ({ deal, cancelledTaskCount }, { stage }) => {
      await refreshDeals(client, path, deal);
      setConfirmation(null);
      setAnnouncement(t("Deal moved") + ": " + t(stageLabels[stage.key]) +
        (stage.outcome === "open" ? "" : " · " + t("Tasks cancelled") + ": " + cancelledTaskCount));
      const previous = trigger.current;
      if (previous && !previous.isConnected) focusDeal(deal.id);
    },
    onError: async (error) => {
      if (error instanceof Problem && ["stale_version", "deal_closed"].includes(error.code)) {
        setConfirmation(null);
        await refreshDeals(client, path);
      }
    },
  });

  function move(deal: Deal, stage: Stage, element?: HTMLElement) {
    if (send.isPending || deal.closedAt || deal.stageId === stage.id) return;
    send.reset();
    setAnnouncement("");
    setPriceRequired(stage.outcome === "won" && deal.value === null);
    if (stage.outcome === "won" && deal.value === null) return;
    trigger.current = element ?? null;
    if (stage.outcome === "open") {
      send.mutate({ deal, stage });
    } else {
      setConfirmation({ deal, stage });
    }
  }

  function restoreFocus(id: string) {
    if (trigger.current?.isConnected) trigger.current.focus();
    else focusDeal(id);
  }

  const feedback = (
    <>
      <span role="status" className="sr-only">{announcement}</span>
      {announcement && <p aria-hidden className="rounded-lg border border-emerald-200 bg-emerald-50 p-3 text-primary">{announcement}</p>}
      {(priceRequired || (!confirmation && send.error instanceof Problem && send.error.code === "value_required")) &&
        <p role="alert" className="rounded-lg bg-red-50 p-3 text-danger">{t("Enter a quote before marking this deal Won.")}</p>}
      {!confirmation && !(send.error instanceof Problem && send.error.code === "value_required") &&
        <MoveFailure error={send.error} />}
      {confirmation && (
        <CloseDeal deal={confirmation.deal} stage={confirmation.stage} sending={send.isPending}
          error={send.error} onClose={() => { setConfirmation(null); send.reset(); }}
          onFocusReturn={() => restoreFocus(confirmation.deal.id)}
          onReload={async () => { setConfirmation(null); await refreshDeals(client, path); }}
          onConfirm={(saved, lossReason) => send.mutate({ deal: saved, stage: confirmation.stage, lossReason })}
        />
      )}
    </>
  );

  return { move, feedback, pending: send.isPending };
}

function focusDeal(id: string) {
  requestAnimationFrame(() => {
    const link = document.querySelector<HTMLElement>("[data-deal-link=" + CSS.escape(id) + "]");
    link?.focus();
  });
}

export function MoveSelect({
  deal, stages, disabled, move,
}: {
  deal: Deal;
  stages: Stage[];
  disabled: boolean;
  move: (deal: Deal, stage: Stage, trigger: HTMLElement) => void;
}) {
  const t = useText();
  if (deal.closedAt || stages.find(({ id }) => id === deal.stageId)?.outcome !== "open")
    return null;
  return (
    <select className="w-full min-h-10 border-dashed py-1.5 text-xs text-secondary sm:text-xs"
      value={deal.stageId} disabled={disabled} aria-label={t("Move") + " " + deal.title}
      onChange={(event) => {
        const stage = stages.find(({ id }) => id === event.currentTarget.value);
        if (stage) move(deal, stage, event.currentTarget);
      }}>
      {stages.map((stage) => <option key={stage.id} value={stage.id}>
        {stage.id === deal.stageId ? t("Move") + " · " : ""}{t(stageLabels[stage.key])}
      </option>)}
    </select>
  );
}

function MoveFailure({ error }: { error: unknown }) {
  const t = useText();
  const code = error instanceof Problem ? error.code : "";
  const message = {
    deal_closed: t("The deal is already closed."),
    reply_pending: t("Wait for the pending reply before closing this deal."),
    reply_unknown: t("Review the reply with unknown delivery before closing this deal."),
    value_required: t("Enter a quote before marking this deal Won."),
  }[code];
  return message
    ? <p role="alert" className="rounded-lg bg-red-50 p-3 text-danger">{message}</p>
    : <Failure error={error} />;
}

function CloseDeal({
  deal, stage, sending, error, onClose, onConfirm, onFocusReturn, onReload,
}: {
  deal: Deal;
  stage: Stage;
  sending: boolean;
  error: unknown;
  onClose: () => void;
  onConfirm: (deal: Deal, reason: string) => void;
  onFocusReturn: () => void;
  onReload: () => Promise<void>;
}) {
  const t = useText();
  const money = useMoney();
  const query = useDeal(deal.id);
  const [reason, setReason] = useState("");
  const label = t(stage.outcome === "won" ? "Confirm Won" : "Confirm Lost");
  const saved = query.data;
  const changed = saved && saved.version !== deal.version;
  return (
    <Dialog.Root open onOpenChange={(open) => { if (!open && !sending) onClose(); }}>
      <Dialog.Portal>
        <Dialog.Overlay className="fixed inset-0 z-60 bg-[#102826]/35" />
        <Dialog.Content className="fixed top-1/2 left-1/2 z-70 max-h-[95dvh] w-[min(450px,95%)] -translate-1/2 space-y-4 overflow-y-auto rounded-2xl bg-white p-5 shadow-lg"
          onCloseAutoFocus={(event) => { event.preventDefault(); onFocusReturn(); }}>
          <Dialog.Title className="text-xl font-semibold">{label}</Dialog.Title>
          <Dialog.Description className="text-secondary">{t("Closing the deal cancels its pending tasks and makes it read-only.")}</Dialog.Description>
          {query.isFetching && !saved ? <Loading /> : <Failure error={query.error} retry={query.refetch} />}
          {saved && (
            <dl className="rounded-xl border bg-muted p-3">
              <dt className="font-semibold">{saved.title}</dt>
              <dd>{saved.value === null ? t("Unquoted") : money(saved.value)}</dd>
              <dd>{t("Pending tasks")}: {saved.pendingTaskCount}</dd>
            </dl>
          )}
          {changed && <Failure error={new Problem(409, "stale_version")} retry={onReload} />}
          <form onSubmit={(event) => { event.preventDefault(); if (saved && !changed) onConfirm(saved, reason); }}>
            {stage.outcome === "lost" && (
              <label>{t("Loss reason (optional)")}
                <textarea maxLength={500} value={reason} onChange={(event) => setReason(event.target.value)} />
              </label>
            )}
            <MoveFailure error={error} />
            <div className="flex flex-wrap justify-end gap-2">
              <Button variant="outline" type="button" disabled={sending} onClick={onClose}>{t("Cancel")}</Button>
              <Button type="submit" variant={stage.outcome === "lost" ? "destructive" : "default"}
                disabled={sending || !!query.error || query.isFetching || !saved || !!changed}>
                {label}
              </Button>
            </div>
          </form>
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
