import { useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { UsersRound, Ticket, Plus, UserMinus } from "lucide-react";
import { useScope, useList, useMembers, write } from "../lib/api";
import { useText, Locale } from "../lib/i18n";
import { useContext } from "react";
import { Button } from "../components/ui/button";
import { Modal } from "../components/ui/dialog";
import { Failure, Loading, More } from "../components/ui/status";
import { TelegramSettings } from "../features/telegram/settings";
import { AssistanceSettings } from "../features/assistance/settings";

type Invite = {
  id: string;
  expiresAt: string;
  state: "active" | "revoked" | "used" | "expired";
};

function Invites() {
  const t = useText();
  const { lang } = useContext(Locale);
  const { path, workspace } = useScope();
  const invites = useList<Invite>("/invites");
  const [issued, setIssued] = useState<(Invite & { code: string }) | null>(
    null,
  );
  const action = useMutation({
    mutationFn: (id?: string) =>
      id
        ? write<undefined>(path + "/invites/" + id, "DELETE")
        : write<Invite & { code: string }>(path + "/invites", "POST"),
    onSuccess: async (result, id) => {
      if (result) setIssued(result);
      else if (issued?.id === id) setIssued(null);
      await invites.refetch();
    },
  });
  return (
    <section className="panel">
      <h2>
        <Ticket />
        {t("Invitations")}
      </h2>
      <p className="text-secondary">
        {t(
          "Share privately with one teammate. Codes expire in 24 hours and can be used once.",
        )}
      </p>
      <Button
        onClick={() => action.mutate(undefined)}
        disabled={action.isPending}
      >
        <Plus />
        {t("Create code")}
      </Button>
      {issued && (
        <div role="status" className="rounded-lg bg-emerald-50 p-4">
          <b>{t("Shown once")}</b>
          <code className="mt-1 block select-all">{issued.code}</code>
        </div>
      )}
      <Failure error={action.error} />
      {invites.isPending ? (
        <Loading />
      ) : invites.error ? (
        <Failure error={invites.error} retry={invites.refetch} />
      ) : (
        !invites.items.length && <p>{t("No invitations")}</p>
      )}
      {invites.items.map((item) => (
        <div key={item.id} className="row">
          <div>
            {t(item.state)}{" "}
            <small className="block">
              {t("Expires")}{" "}
              {new Date(item.expiresAt).toLocaleString(lang, {
                timeZone: workspace.zone,
                dateStyle: "medium",
                timeStyle: "short",
              })}
            </small>
          </div>
          {item.state === "active" && (
            <Button
              variant="outline"
              onClick={() => action.mutate(item.id)}
              disabled={action.isPending}
            >
              {t("Revoke")}
            </Button>
          )}
        </div>
      ))}
      <More query={invites} />
    </section>
  );
}

export function Settings() {
  const t = useText();
  const { workspace, path } = useScope();
  const owner = workspace.role === "owner";
  const members = useMembers();
  const remove = useMutation({
    mutationFn: (id: string) =>
      write(path + "/members/" + encodeURIComponent(id), "DELETE"),
    onSuccess: async () => {
      await members.refetch();
    },
  });
  return (
    <main className="max-w-5xl space-y-6">
      <header>
        <h1>{t("Settings")}</h1>
        <p>
          {workspace.name} · {workspace.zone} · {workspace.currency}
        </p>
      </header>
      <div className="grid items-start gap-5 md:grid-cols-2">
        <section className="panel">
          <h2>
            <UsersRound />
            {t("Team")}
          </h2>
          {members.isPending ? (
            <Loading />
          ) : (
            <Failure error={members.error} retry={members.refetch} />
          )}
          {members.data?.map((member) => (
            <div key={member.userId} className="row">
              <div className="flex items-center gap-3">
                <span className="avatar">
                  {member.displayName.slice(0, 1).toUpperCase()}
                </span>
                <span>
                  <b>{member.displayName}</b>
                  <small className="block">
                    {t(member.role === "owner" ? "Owner" : "Member")}
                  </small>
                </span>
              </div>
              {owner && member.role === "member" && (
                <Modal
                  title={t("Remove member?")}
                  trigger={
                    <Button variant="outline" disabled={remove.isPending}>
                      <UserMinus />
                      {t("Remove")}
                    </Button>
                  }
                >
                  <p>
                    <b>{member.displayName}</b>
                  </p>
                  <p>
                    {t(
                      "Their open deals and pending tasks will be unassigned.",
                    )}
                  </p>
                  <Failure error={remove.error} />
                  <Button
                    variant="destructive"
                    disabled={remove.isPending}
                    onClick={() => remove.mutate(member.userId)}
                  >
                    {t("Remove")}
                  </Button>
                </Modal>
              )}
            </div>
          ))}
        </section>
        {owner && <Invites />}
        <TelegramSettings />
        <AssistanceSettings />
      </div>
    </main>
  );
}
