import { useContext, useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { NotebookPen } from "lucide-react";
import { useMembers, useScope, useList, write } from "../../lib/api";
import { Locale, useText } from "../../lib/i18n";
import { Button } from "../../components/ui/button";
import { Failure, Loading, More } from "../../components/ui/status";

type Note = { id: string; text: string; authorId: string; createdAt: string };

export function Notes({ contactId }: { contactId: string }) {
  const t = useText();
  const { lang } = useContext(Locale);
  const { workspace, path } = useScope();
  const resource = "/contacts/" + encodeURIComponent(contactId) + "/notes";
  const notes = useList<Note>(resource);
  const members = useMembers();
  const [text, setText] = useState("");
  const add = useMutation({
    mutationFn: () =>
      write<Note>(path + resource, "POST", { text: text.trim() }),
    onSuccess: async () => {
      setText("");
      await notes.refetch();
    },
  });
  const formatter = new Intl.DateTimeFormat(lang, {
    timeZone: workspace.zone,
    dateStyle: "medium",
    timeStyle: "short",
  });
  return (
    <section className="panel">
      <h2>
        <NotebookPen />
        {t("Internal notes")}
      </h2>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          if (text.trim() && !add.isPending) add.mutate();
        }}
      >
        <label>
          {t("Internal note")}
          <textarea
            maxLength={4000}
            value={text}
            disabled={add.isPending}
            onChange={(e) => setText(e.target.value)}
            required
          />
        </label>
        <Failure error={add.error} />
        <div className="flex flex-wrap items-center justify-between gap-2">
          <small>{t("Only visible to your team")}</small>
          <Button disabled={!text.trim() || add.isPending}>
            {t("Add note")}
          </Button>
        </div>
      </form>
      <Failure error={members.error} retry={members.refetch} />
      <Failure error={notes.error} retry={notes.refetch} />
      {notes.isPending ? (
        <Loading />
      ) : (
        !notes.error &&
        !notes.items.length && (
          <p className="text-secondary">{t("No notes yet")}</p>
        )
      )}
      {notes.items.map((note) => (
        <article key={note.id} className="space-y-2 border-t pt-4">
          <header className="flex flex-wrap items-baseline justify-between gap-1">
            <b>
              {members.data?.find((member) => member.userId === note.authorId)
                ?.displayName ?? (members.data ? t("Former member") : "…")}
            </b>
            <time className="text-xs text-secondary" dateTime={note.createdAt}>
              {formatter.format(new Date(note.createdAt))} · {workspace.zone}
            </time>
          </header>
          <p className="whitespace-pre-wrap">{note.text}</p>
        </article>
      ))}
      <More query={notes} />
    </section>
  );
}
