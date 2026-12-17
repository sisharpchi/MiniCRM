import { useId, useState, type FormEvent } from "react";
import { Plus } from "lucide-react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useNavigate } from "react-router-dom";
import { Button } from "../../components/ui/button";
import { Modal } from "../../components/ui/dialog";
import { Failure, Loading, More } from "../../components/ui/status";
import { Problem, useList, useMembers, useScope, write } from "../../lib/api";
import { useText } from "../../lib/i18n";
import { dealPath, refreshDeals, type Deal } from "./api";

export function DealEditor({
  deal,
  contact,
}: {
  deal?: Deal;
  contact?: Deal["contact"];
}) {
  const t = useText();
  const [open, setOpen] = useState(false);
  const label = t(deal ? "Edit deal" : "Add deal");
  return (
    <Modal trigger={<Button variant={deal ? "outline" : "default"}>{!deal && <Plus aria-hidden />}{label}</Button>}
      title={label} open={open} onOpenChange={setOpen}>
      <DealForm deal={deal} contact={contact} onClose={() => setOpen(false)} />
    </Modal>
  );
}

function DealForm({
  deal,
  contact,
  onClose,
}: {
  deal?: Deal;
  contact?: Deal["contact"];
  onClose: () => void;
}) {
  const t = useText();
  const { path, workspace } = useScope();
  const client = useQueryClient();
  const navigate = useNavigate();
  const quoteHelp = useId();
  const [selected, setSelected] = useState(contact);
  const [title, setTitle] = useState(deal?.title ?? "");
  const [value, setValue] = useState(deal?.value ?? "");
  const [version] = useState(deal?.version);
  const [origin] = useState(() => window.location.pathname + window.location.search);
  const [assignee, setAssignee] = useState(deal?.assigneeId ?? "");
  const [term, setTerm] = useState("");
  const [invalidValue, setInvalidValue] = useState(false);
  const [stale, setStale] = useState(false);
  const members = useMembers();
  const contacts = useList<Deal["contact"]>("/contacts" + (term.trim() ? "?q=" + encodeURIComponent(term.trim()) : ""), undefined, !deal && !contact);
  const save = useMutation({
    mutationFn: (fields: { title: string; value: string | null; assigneeId: string | null }) =>
      deal
        ? write<Deal>(path + dealPath(deal.id), "PUT", { ...fields, version })
        : write<Deal>(path + "/deals", "POST", { ...fields, contactId: selected?.id }),
    onSuccess: async (saved) => {
      await refreshDeals(client, path, saved);
      onClose();
      if (!deal && window.location.pathname + window.location.search === origin)
        navigate("/w/" + encodeURIComponent(workspace.id) + dealPath(saved.id));
    },
    onError: async (error) => {
      if (error instanceof Problem && error.status === 409) {
        setStale(true);
        await refreshDeals(client, path);
      }
    },
  });

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const amount = value.trim().replace(",", ".");
    if (amount && !/^\d{1,16}(?:\.\d{1,2})?$/.test(amount)) {
      setInvalidValue(true);
      return;
    }
    save.mutate({ title: title.trim(), value: amount || null, assigneeId: assignee || null });
  }

  return (
    <form onSubmit={submit}>
      {contact || deal ? (
        <div><span className="block text-secondary">{t("Contact")}</span>{(contact ?? deal?.contact)?.name}</div>
      ) : (
        <>
          <label>{t("Search contacts")}
            <input type="search" value={term} maxLength={254} onChange={(event) => setTerm(event.target.value)} />
          </label>
          {contacts.isPending ? <Loading /> : <Failure error={contacts.error} retry={contacts.refetch} />}
          <label>{t("Contact")}
            <select required value={selected?.id ?? ""} aria-label={t("Contact")}
              onChange={(event) => setSelected(contacts.items.find(({ id }) => id === event.target.value))}>
              <option value="">{t("Select a contact")}</option>
              {selected && !contacts.items.some(({ id }) => id === selected.id) &&
                <option value={selected.id}>{selected.name}</option>}
              {contacts.items.map(({ id, name }) => <option key={id} value={id}>{name}</option>)}
            </select>
          </label>
          <More query={contacts} />
        </>
      )}
      <label>{t("Deal title")}
        <input required maxLength={200} value={title} onChange={(event) => setTitle(event.target.value)} />
      </label>
      <div>
        <label>{t("Quote (UZS)")}
          <input inputMode="decimal" maxLength={24} value={value} aria-invalid={invalidValue} aria-describedby={quoteHelp}
            onChange={(event) => { setValue(event.target.value); setInvalidValue(false); }} />
        </label>
        <small id={quoteHelp}>{t("Leave blank if a quote has not been provided.")}</small>
      </div>
      {invalidValue && <p role="alert" className="text-danger">{t("Enter a nonnegative amount with at most two decimal places.")}</p>}
      <label>{t("Assignee")}
        <select value={assignee} aria-label={t("Assignee")} disabled={members.isPending || !!members.error}
          onChange={(event) => setAssignee(event.target.value)}>
          <option value="">{t("Unassigned")}</option>
          {members.data?.map(({ userId, displayName }) =>
            <option key={userId} value={userId}>{displayName}</option>)}
          {assignee && !members.data?.some(({ userId }) => userId === assignee) &&
            <option value={assignee}>{t("Former member")}</option>}
        </select>
      </label>
      <Failure error={members.error} retry={members.refetch} />
      <Failure error={save.error} />
      <div className="flex justify-end gap-2">
        <Button type="button" variant="outline" disabled={save.isPending} onClick={onClose}>{t("Cancel")}</Button>
        <Button type="submit" disabled={save.isPending || stale || !title.trim() || (!selected && !deal) || members.isPending || !!members.error}>
          {t("Save deal")}
        </Button>
      </div>
    </form>
  );
}
