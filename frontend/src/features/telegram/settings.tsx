import { useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { Send } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Modal } from "../../components/ui/dialog";
import { Failure, Loading } from "../../components/ui/status";
import { Problem, request, useScope, write } from "../../lib/api";
import { useTelegramText } from "./text";

type Connection = {
  state: "disconnected" | "connecting" | "active" | "disconnecting" | "failed";
  botUsername: string | null;
  version: number;
  canRetry: boolean;
};

export function TelegramSettings() {
  const { workspace, path } = useScope();
  const t = useTelegramText();
  const owner = workspace.role === "owner";
  const endpoint = path + "/telegram";
  const [token, setToken] = useState("");
  const [disconnectOpen, setDisconnectOpen] = useState(false);
  const connection = useQuery({
    queryKey: [endpoint],
    queryFn: ({ signal }) => request<Connection>(endpoint, { signal }),
    refetchInterval: 15000,
  });
  const change = useMutation({
    mutationFn: async (action: "connect" | "disconnect") => {
      if (action === "connect")
        await write<Connection>(endpoint + "/connect", "POST", { token: token.trim() });
      else
        await write(endpoint, "DELETE", undefined, connection.data?.version);
    },
    onSettled: () => connection.refetch(),
    onSuccess: (_, action) => {
      if (action === "connect") setToken("");
      setDisconnectOpen(false);
    },
  });
  const status = connection.data;
  const errorCode = change.error instanceof Problem ? change.error.code : null;
  const errorText = errorCode === "telegram_bot_mismatch"
    ? t("Use the same bot to keep this workspace’s chat history linked.")
    : errorCode === "telegram_bot_in_use" || errorCode === "telegram_webhook_in_use"
      ? t("The bot is already connected elsewhere.")
      : null;
  const connected = status?.state === "active";
  const transitional = status?.state === "connecting" || status?.state === "disconnecting";
  const canChange = !transitional || status?.canRetry === true;

  return (
    <section className="panel">
      <h2><Send aria-hidden />{t("Telegram connection")}</h2>
      {connection.isPending ? <Loading /> : <Failure error={connection.error} retry={connection.refetch} />}
      {status && (
        <p role="status" className="wrap-anywhere">
          {t(status.state === "failed" ? "connection failed" : status.state)}
          {status.botUsername && <> · @{status.botUsername}</>}
        </p>
      )}
      {owner && status && (
        <>
          <p className="text-secondary">{t("Use a dedicated bot for private text inquiries.")}</p>
          {!connected && canChange && (
            <form className="grid gap-3" onSubmit={(event) => {
              event.preventDefault();
              if (!change.isPending && token.trim()) change.mutate("connect");
            }}>
              <label>
                {t("Bot token")}
                <input type="password" required maxLength={256} autoComplete="off" spellCheck={false}
                  value={token} onChange={(event) => setToken(event.target.value)} />
              </label>
              <Button disabled={change.isPending || !token.trim()}>{t("Connect bot")}</Button>
            </form>
          )}
          {status.version > 0 && status.state !== "disconnected" && canChange && (
            <Modal open={disconnectOpen} onOpenChange={setDisconnectOpen} title={t("Disconnect this bot?")}
              trigger={<Button variant="outline">{t("Disconnect bot")}</Button>}>
              <p>{t("Conversation history will be kept.")}</p>
              <Failure error={change.error} />
              <Button variant="destructive" disabled={change.isPending} onClick={() => change.mutate("disconnect")}>
                {t("Disconnect bot")}
              </Button>
            </Modal>
          )}
          {!disconnectOpen && (errorText
            ? <p role="alert" className="text-danger">{errorText}</p>
            : <Failure error={change.error} />)}
        </>
      )}
    </section>
  );
}
