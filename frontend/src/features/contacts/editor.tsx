import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Pencil, Plus, Trash2 } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Modal } from "../../components/ui/dialog";
import { Failure } from "../../components/ui/status";
import { Problem, useScope, write } from "../../lib/api";
import { useText } from "../../lib/i18n";

export interface Contact {
  id: string;
  name: string;
  phone: string | null;
  email: string | null;
  version: number;
  matchWarning: boolean;
}

type EditorProps = { contact?: Contact; onSave: (contact: Contact) => void };
export function ContactEditor({ contact, onSave }: EditorProps) {
  const t = useText();
  const [open, setOpen] = useState(false);
  const title = contact ? t("Edit contact") : t("Add contact");
  return (
    <Modal
      open={open}
      onOpenChange={setOpen}
      title={title}
      trigger={
        <Button variant={contact ? "outline" : "default"}>
          {contact ? <Pencil /> : <Plus />}
          {title}
        </Button>
      }
    >
      <ContactForm
        contact={contact}
        onSave={(saved) => {
          setOpen(false);
          onSave(saved);
        }}
      />
    </Modal>
  );
}

function ContactForm({ contact, onSave }: EditorProps) {
  const { path } = useScope();
  const t = useText();
  const client = useQueryClient();
  // Keep the exact version the operator opened, even during a background refresh.
  const [original] = useState(contact);
  const [version, setVersion] = useState(original?.version);
  const resource = original
    ? "/contacts/" + encodeURIComponent(original.id)
    : "/contacts";
  const save = useMutation({
    mutationFn: (input: FormData) => {
      const read = (name: string) => String(input.get(name)).trim();
      return write<Contact>(path + resource, original ? "PUT" : "POST", {
        name: read("name"),
        phone: read("phone") || null,
        email: read("email") || null,
        version,
      });
    },
    onError: async (error) => {
      if (error instanceof Problem && error.status === 409)
        await client.invalidateQueries({ queryKey: [path, resource] });
    },
  });
  const stale = contact && contact.version !== version;
  return (
    <form
      autoComplete="off"
      onSubmit={(event) => {
        event.preventDefault();
        if (!stale && !save.isPending)
          save.mutate(new FormData(event.currentTarget), { onSuccess: onSave });
      }}
    >
      <label>
        {t("Name")}
        <input
          name="name"
          required
          maxLength={200}
          pattern=".*\S.*"
          defaultValue={original?.name}
        />
      </label>
      <label>
        {t("Phone")}
        <input
          name="phone"
          type="tel"
          maxLength={50}
          defaultValue={original?.phone ?? ""}
        />
      </label>
      <label>
        {t("Email")}
        <input
          name="email"
          type="email"
          maxLength={254}
          defaultValue={original?.email ?? ""}
        />
      </label>
      <Failure error={save.error} />
      {stale && (
        <section className="space-y-2 rounded-lg bg-muted p-3">
          <b>{t("Current record")}</b>
          <p>
            {[contact.name, contact.phone, contact.email]
              .filter(Boolean)
              .join(" · ")}
          </p>
          <Button
            type="button"
            variant="outline"
            onClick={() => {
              setVersion(contact.version);
              save.reset();
            }}
          >
            {t("Edit contact")}
          </Button>
        </section>
      )}
      <Button disabled={save.isPending || stale}>{t("Save contact")}</Button>
    </form>
  );
}

export function DeleteContact({
  contact,
  onDelete,
}: {
  contact: Contact;
  onDelete: () => void;
}) {
  const { path } = useScope();
  const t = useText();
  const client = useQueryClient();
  const resource = "/contacts/" + encodeURIComponent(contact.id);
  const [confirmed, setConfirmed] = useState<Contact | null>(null);
  const remove = useMutation({
    mutationFn: (version: number) =>
      write(path + resource, "DELETE", undefined, version),
    onError: async (error) => {
      if (error instanceof Problem && error.code === "stale_version")
        await client.invalidateQueries({ queryKey: [path, resource] });
    },
  });
  return (
    <Modal
      open={!!confirmed}
      onOpenChange={(open) => {
        setConfirmed(open ? contact : null);
        remove.reset();
      }}
      title={t("Permanently delete this contact?")}
      trigger={
        <Button variant="ghost" className="text-danger">
          <Trash2 />
          {t("Delete contact")}
        </Button>
      }
    >
      <b>{confirmed?.name}</b>
      {remove.error instanceof Problem &&
      remove.error.code === "contact_in_use" ? (
        <p role="alert" className="text-danger">
          {t("A contact with linked history cannot be deleted.")}
        </p>
      ) : (
        <Failure error={remove.error} />
      )}
      <Button
        disabled={remove.isPending || confirmed?.version !== contact.version}
        variant="destructive"
        onClick={() => {
          if (confirmed)
            remove.mutate(confirmed.version, { onSuccess: onDelete });
        }}
      >
        {t("Delete")}
      </Button>
    </Modal>
  );
}
