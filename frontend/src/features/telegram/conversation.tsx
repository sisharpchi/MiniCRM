import { useContext, useState, type ReactNode } from "react";
import { useMutation } from "@tanstack/react-query";
import { Send } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Modal } from "../../components/ui/dialog";
import { Failure, Loading, More } from "../../components/ui/status";
import { Problem, request, useList, useScope, write } from "../../lib/api";
import { Locale } from "../../lib/i18n";
import { useTelegramText } from "./text";

const deliveryLabels = {
  pending: "Sending to Telegram",
  accepted: "Accepted by Telegram",
  failed: "Telegram rejected the reply",
  unknown: "Delivery unknown",
} as const;

type Delivery = keyof typeof deliveryLabels;
type Attempt = {
  requestId: string;
  state: Delivery;
  messageId: string;
  acknowledgedAt: string | null;
};
type Message = {
  id: string;
  text: string;
  createdAt: string;
  requestId: string | null;
  acknowledgedAt: string | null;
  state: "received" | Delivery;
};
type Review = { recipient: string; botUsername: string; text: string; proof: string; expiresAt: string };

export function TelegramConversation({
  dealId, canReply, draftSuggestion,
}: {
  dealId: string;
  canReply: boolean;
  draftSuggestion?: (current: string, replace: (text: string) => void) => ReactNode;
}) {
  const { workspace, path } = useScope();
  const { lang } = useContext(Locale);
  const t = useTelegramText();
  const resource = "/deals/" + encodeURIComponent(dealId);
  const replies = path + resource + "/replies";
  const thread = useList<Message>(resource + "/messages", 12000);
  const [text, setText] = useState("");
  const [reviewOpen, setReviewOpen] = useState(false);
  const [expired, setExpired] = useState(false);
  const [outcome, setOutcome] = useState<Attempt | null>(null);
  const [checkId, setCheckId] = useState<string | null>(null);
  const preview = useMutation({
    mutationFn: (body: string) => write<Review>(replies + "/preview", "POST", { text: body }),
  });
  function updateText(next: string) {
    setText(next);
    setExpired(false);
    setReviewOpen(false);
    preview.reset();
  }
  function acceptResult(result: Attempt) {
    setOutcome(result);
    setCheckId(result.state === "pending" ? result.requestId : null);
    if (result.state === "accepted") updateText("");
    void thread.refetch();
  }
  const send = useMutation({
    mutationFn: ({ proof, text: body, requestId }: Review & { requestId: string }) =>
      write<Attempt>(replies, "POST", { proof, text: body, requestId }),
    onSuccess: acceptResult,
    onError: (error, vars) => {
      if (!(error instanceof Problem) || error.status >= 500)
        setCheckId(vars.requestId);
      void thread.refetch();
    },
  });
  const check = useMutation({
    mutationFn: (id: string) => request<Attempt>(replies + "/" + encodeURIComponent(id)),
    onSuccess: acceptResult,
  });
  const acknowledge = useMutation({
    mutationFn: (id: string) => write<Attempt>(replies + "/" + encodeURIComponent(id) + "/acknowledge", "POST", { understood: true }),
    onSuccess: acceptResult,
  });
  const recorded = checkId ? thread.items.find((item) => item.requestId === checkId) : undefined;
  const unresolvedRequest = recorded?.state === "accepted" || recorded?.state === "failed" ? null : checkId;
  const blocked =
    thread.items.some((item) => item.state === "pending" || (item.state === "unknown" && !item.acknowledgedAt)) ||
    (outcome?.state === "unknown" && !outcome.acknowledgedAt && !thread.items.some(
      (item) => item.requestId === outcome.requestId && item.acknowledgedAt));
  const review = preview.data;

  return (
    <section className="panel min-w-0">
      <h2><Send aria-hidden />{t("Telegram conversation")}</h2>
      {thread.isPending ? <Loading /> : (
        <Failure error={thread.error} retry={thread.refetch} />
      )}
      {!thread.isPending && !thread.error && thread.items.length === 0 && <p>{t("No messages yet")}</p>}
      <ul className="grid gap-3">
        {thread.items.map((message) => (
          <li key={message.id} className={"rounded-lg border p-3 " + (message.state === "received" ? "" : "bg-emerald-50/40")}>
            <div className="flex flex-wrap items-center justify-between gap-2 text-secondary">
              <b>{t(message.state === "received" ? "Customer message" : deliveryLabels[message.state])}</b>
              <time dateTime={message.createdAt}>
                {new Date(message.createdAt).toLocaleString(lang, {
                  timeZone: workspace.zone, dateStyle: "medium", timeStyle: "short",
                })}
              </time>
            </div>
            <p className="mt-2 whitespace-pre-wrap wrap-anywhere">{message.text}</p>
            {message.state === "unknown" && (message.acknowledgedAt
              ? <p className="mt-2">{t("Unknown delivery acknowledged")}</p>
              : message.requestId && <Modal title={t("Acknowledge unknown delivery")}
                trigger={<Button className="mt-2" variant="outline">{t("Acknowledge unknown delivery")}</Button>}>
                <p>{t("The customer may have received this reply. Check before sending another.")}</p>
                <Failure error={acknowledge.error} />
                <Button disabled={acknowledge.isPending} onClick={() => acknowledge.mutate(message.requestId!)}>
                  {t("I understand")}
                </Button>
              </Modal>)}
          </li>
        ))}
      </ul>
      <More query={thread} />
      {unresolvedRequest && (
        <div className="grid justify-items-start gap-2">
          <p role="status">{t("The send response was interrupted. Check status before sending again.")}</p>
          <Button variant="outline" disabled={check.isPending} onClick={() => check.mutate(unresolvedRequest)}>
            {t("Check delivery status")}
          </Button>
          <Failure error={check.error} />
        </div>
      )}
      {outcome && <p role="status">{t(deliveryLabels[outcome.state])}</p>}
      <Failure error={send.error} />
      {canReply ? (
        <>
          <label>
            {t("Reply text")}
            <textarea rows={4} maxLength={4096} value={text} disabled={send.isPending || !!unresolvedRequest}
              onChange={(event) => updateText(event.target.value)} />
          </label>
          {!send.isPending && !unresolvedRequest && draftSuggestion?.(text, updateText)}
          {expired && <p role="alert">{t("Review expired. Review the text again before sending.")}</p>}
          <Modal open={reviewOpen} onOpenChange={(open) => {
            setReviewOpen(open);
            if (open) {
              setExpired(false);
              preview.mutate(text);
            } else {
              preview.reset();
            }
          }} title={t("Review reply")} trigger={
            <Button disabled={!text.trim() || send.isPending || !!unresolvedRequest || blocked}>
              {t("Review reply")}
            </Button>
          }>
            {preview.isPending && <Loading />}
            <Failure error={preview.error} />
            {review && (
              <>
                <dl>
                  <dt>{t("Recipient")}</dt><dd className="font-medium wrap-anywhere">{review.recipient}</dd>
                  <dt>{t("Bot")}</dt><dd>@{review.botUsername}</dd>
                </dl>
                <p className="rounded-lg border p-3 whitespace-pre-wrap wrap-anywhere">{review.text}</p>
                <Button disabled={send.isPending} onClick={() => {
                  if (Date.parse(review.expiresAt) <= Date.now()) {
                    setExpired(true);
                  } else {
                    setOutcome(null);
                    send.mutate({ ...review, requestId: crypto.randomUUID() });
                  }
                  setReviewOpen(false);
                  preview.reset();
                }}>{t("Confirm and send")}</Button>
              </>
            )}
          </Modal>
        </>
      ) : <p className="text-secondary">{t("Reply sending is unavailable for this deal.")}</p>}
    </section>
  );
}
