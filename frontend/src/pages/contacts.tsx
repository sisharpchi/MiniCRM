import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Link, useLocation, useNavigate, useParams } from "react-router-dom";
import { ArrowLeft, ChevronRight, Search } from "lucide-react";
import {
  ContactEditor,
  DeleteContact,
  type Contact,
} from "../features/contacts/editor";
import { Notes } from "../features/contacts/notes";
import { AssistanceRequest } from "../features/assistance/request";
import { DealEditor } from "../features/deals/editor";
import { Failure, Loading, More } from "../components/ui/status";
import { request, useList, useScope } from "../lib/api";
import { useText } from "../lib/i18n";

export function Contacts() {
  const t = useText();
  const { workspace } = useScope();
  const navigate = useNavigate();
  const [search, setSearch] = useState("");
  const term = search.trim();
  const contacts = useList<Contact>(
    "/contacts" + (term ? "?q=" + encodeURIComponent(term) : ""),
  );
  const base = "/w/" + workspace.id + "/contacts/";
  return (
    <main className="max-w-5xl space-y-6">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <h1>{t("Contacts")}</h1>
        <ContactEditor
          onSave={(contact) =>
            navigate(base + contact.id, {
              state: {
                warningVersion: contact.matchWarning ? contact.version : null,
              },
            })
          }
        />
      </header>
      <section className="panel">
        <label className="relative">
          <Search
            aria-hidden
            className="absolute left-3 top-3 size-5 text-secondary"
          />
          <input
            type="search"
            maxLength={254}
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            className="pl-10"
            placeholder={t("Name, phone or email")}
            aria-label={t("Search contacts")}
          />
        </label>
        {contacts.isPending ? (
          <Loading />
        ) : contacts.error ? (
          <Failure error={contacts.error} retry={contacts.refetch} />
        ) : (
          contacts.items.length === 0 && (
            <p role="status" className="text-secondary">
              {term ? t("No matches") : t("No contacts yet")}
            </p>
          )
        )}
        <ul className="divide-y">
          {contacts.items.map((contact) => (
            <li key={contact.id}>
              <Link
                className="flex items-center gap-3 py-4 hover:text-primary"
                to={base + contact.id}
              >
                <span className="avatar" aria-hidden>
                  {contact.name.slice(0, 1).toUpperCase()}
                </span>
                <span className="grid flex-1 gap-1 sm:grid-cols-3 sm:gap-3">
                  <b>{contact.name}</b>
                  <span>{contact.phone}</span>
                  <span>{contact.email}</span>
                </span>
                <ChevronRight
                  className="size-5 shrink-0 text-secondary"
                  aria-hidden
                />
              </Link>
            </li>
          ))}
        </ul>
        <More query={contacts} />
      </section>
    </main>
  );
}

export function ContactDetail() {
  const { contactId = "" } = useParams();
  return <Profile key={contactId} id={contactId} />;
}

function Profile({ id }: { id: string }) {
  const t = useText();
  const { workspace, path } = useScope();
  const navigate = useNavigate();
  const { state } = useLocation();
  const client = useQueryClient();
  const base = "/w/" + workspace.id + "/contacts";
  const resource = "/contacts/" + encodeURIComponent(id);
  const detail = useQuery({
    queryKey: [path, resource],
    queryFn: ({ signal }) => request<Contact>(path + resource, { signal }),
  });
  const contact = detail.data;
  return (
    <main className="max-w-5xl space-y-5">
      <Link
        to={base}
        className="inline-flex items-center gap-2 font-medium text-primary"
      >
        <ArrowLeft size={16} />
        {t("All contacts")}
      </Link>
      {detail.isPending ? (
        <Loading />
      ) : detail.error ? (
        <Failure error={detail.error} retry={detail.refetch} />
      ) : (
        contact && (
          <div className="grid items-start gap-5 md:grid-cols-[2fr_3fr]">
            <section className="panel">
              <h1>{contact.name}</h1>
              {state?.warningVersion === contact.version && (
                <p
                  role="status"
                  className="rounded-lg bg-amber-50 p-3 text-amber-950"
                >
                  {t(
                    "Another contact has the same phone or email. Both records were kept.",
                  )}
                </p>
              )}
              <dl className="grid gap-3">
                <div>
                  <dt className="text-secondary">{t("Phone")}</dt>
                  <dd>{contact.phone ?? "—"}</dd>
                </div>
                <div>
                  <dt className="text-secondary">{t("Email")}</dt>
                  <dd>{contact.email ?? "—"}</dd>
                </div>
              </dl>
              <div className="row">
                <DealEditor contact={contact} />
                <AssistanceRequest kind="summary" contactId={contact.id} />
                <ContactEditor
                  contact={contact}
                  onSave={(saved) => {
                    client.setQueryData([path, resource], saved);
                    navigate(base + "/" + saved.id, {
                      replace: true,
                      state: {
                        warningVersion: saved.matchWarning
                          ? saved.version
                          : null,
                      },
                    });
                  }}
                />
                <DeleteContact
                  contact={contact}
                  onDelete={() => navigate(base, { replace: true })}
                />
              </div>
            </section>
            <Notes contactId={id} />
          </div>
        )
      )}
    </main>
  );
}
