import { useId, useState, type FormEvent } from "react";
import { Plus } from "lucide-react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Button } from "../../components/ui/button";
import { Modal } from "../../components/ui/dialog";
import { Failure, Loading, More } from "../../components/ui/status";
import { Problem, useList, useMembers, useScope, write } from "../../lib/api";
import { useText } from "../../lib/i18n";
import type { Deal, DealList } from "../deals/api";
import { refreshTasks, type Task } from "./api";
import { toLocalDue, toUtcDue } from "./due-time";

type RelatedDeal = Pick<Deal, "id" | "title">;

export function TaskEditor({
  deal,
  task,
}: {
  deal?: RelatedDeal;
  task?: Task;
}) {
  const t = useText();
  const [open, setOpen] = useState(false);
  const label = t(task ? "Edit task" : "Add task");
  return (
    <Modal
      trigger={
        <Button type="button" variant={task ? "outline" : "default"}>
          {!task && <Plus aria-hidden />}
          {label}
        </Button>
      }
      title={label}
      open={open}
      onOpenChange={setOpen}
    >
      <TaskForm deal={deal} task={task} onClose={() => setOpen(false)} />
    </Modal>
  );
}

function TaskForm({
  deal,
  task,
  onClose,
}: {
  deal?: RelatedDeal;
  task?: Task;
  onClose: () => void;
}) {
  const t = useText();
  const { workspace, path, identity } = useScope();
  const dueHelp = useId();
  const client = useQueryClient();
  const members = useMembers();
  const [title, setTitle] = useState(task?.title ?? "");
  const [initial] = useState(task);
  const [due, setDue] = useState(() =>
    task ? toLocalDue(task.dueAt, workspace.zone) : "",
  );
  const [assignee, setAssignee] = useState(
    task ? (task.assigneeId ?? "") : identity.userId,
  );
  const [selected, setSelected] = useState<RelatedDeal | undefined>(deal);
  const [search, setSearch] = useState("");
  const [invalidDue, setInvalidDue] = useState(false);
  const [stale, setStale] = useState(false);
  const deals = useList<Deal, DealList>(
    "/deals" + (search.trim() ? "?q=" + encodeURIComponent(search.trim()) : ""),
    undefined,
    !deal && !task,
  );
  const openDeals = deals.items.filter((item) => !item.closedAt);
  const save = useMutation({
    mutationFn: (fields: object) =>
      initial
        ? write<Task>(
            path + "/tasks/" + encodeURIComponent(initial.id),
            "PATCH",
            fields,
          )
        : write<Task>(path + "/tasks", "POST", fields),
    onSuccess: async () => {
      await refreshTasks(client, path);
      onClose();
    },
    onError: async (error) => {
      if (error instanceof Problem && error.status === 409 && initial) {
        setStale(true);
        await refreshTasks(client, path);
      }
    },
  });
  const closed =
    save.error instanceof Problem && save.error.code === "deal_closed";

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (save.isPending || stale) return;
    const dueAt = toUtcDue(due, workspace.zone);
    if (!dueAt) {
      setInvalidDue(true);
      return;
    }
    const cleanTitle = title.trim();
    if (initial) {
      save.mutate({
        version: initial.version,
        ...(cleanTitle !== initial.title && { title: cleanTitle }),
        ...(due !== toLocalDue(initial.dueAt, workspace.zone) && { dueAt }),
        ...((assignee || null) !== initial.assigneeId && {
          assigneeId: assignee || null,
        }),
      });
    } else {
      save.mutate({
        title: cleanTitle,
        dueAt,
        ...(selected && { dealId: selected.id }),
        ...(assignee !== identity.userId && { assigneeId: assignee || null }),
      });
    }
  }
  const changed =
    !initial ||
    initial.title !== title.trim() ||
    toLocalDue(initial.dueAt, workspace.zone) !== due ||
    initial.assigneeId !== (assignee || null);

  return (
    <form onSubmit={submit}>
      <label>
        {t("Task title")}
        <input
          value={title}
          maxLength={200}
          required
          onChange={(event) => setTitle(event.target.value)}
        />
      </label>
      <div>
        <label>
          {t("Due date and time")}
          <input
            type="datetime-local"
            value={due}
            required
            aria-describedby={dueHelp}
            aria-invalid={invalidDue}
            onChange={(event) => {
              setDue(event.target.value);
              setInvalidDue(false);
            }}
          />
        </label>
        <small id={dueHelp}>{workspace.zone}</small>
      </div>
      {invalidDue && (
        <p role="alert" className="text-danger">
          {t("Enter a valid due time in the workspace time zone.")}
        </p>
      )}
      <label>
        {t("Assignee")}
        <select
          aria-label={t("Assignee")}
          value={assignee}
          disabled={members.isPending || !!members.error}
          onChange={(event) => setAssignee(event.target.value)}
        >
          <option value="">{t("Unassigned")}</option>
          {members.data?.map(({ userId, displayName }) => (
            <option key={userId} value={userId}>
              {displayName}
            </option>
          ))}
          {assignee &&
            !members.data?.some(({ userId }) => userId === assignee) && (
              <option value={assignee}>{t("Former member")}</option>
            )}
        </select>
      </label>
      <Failure error={members.error} retry={members.refetch} />
      {deal || task?.dealId ? (
        <p>
          <span className="block text-secondary">{t("Deal")}</span>
          {deal?.title ?? task?.dealTitle}
        </p>
      ) : (
        !task && (
          <>
            <label>
              {t("Search deals or contacts")}
              <input
                type="search"
                value={search}
                maxLength={200}
                onChange={(event) => setSearch(event.target.value)}
              />
            </label>
            {deals.isPending ? (
              <Loading />
            ) : (
              <Failure error={deals.error} retry={deals.refetch} />
            )}
            <label>
              {t("Deal")}
              <select
                aria-label={t("Deal")}
                value={selected?.id ?? ""}
                onChange={(event) =>
                  setSelected(
                    openDeals.find(({ id }) => id === event.target.value),
                  )
                }
              >
                <option value="">{t("Standalone task")}</option>
                {selected &&
                  !openDeals.some(({ id }) => id === selected.id) && (
                    <option value={selected.id}>{selected.title}</option>
                  )}
                {openDeals.map((item) => (
                  <option key={item.id} value={item.id}>
                    {item.title}
                  </option>
                ))}
              </select>
            </label>
            <More query={deals} />
          </>
        )
      )}
      {closed ? (
        <p role="alert" className="text-danger">
          {t("Closed deals cannot have new tasks.")}
        </p>
      ) : (
        <Failure error={save.error} />
      )}
      <div className="flex justify-end gap-2">
        <Button
          variant="outline"
          type="button"
          disabled={save.isPending}
          onClick={onClose}
        >
          {t("Cancel")}
        </Button>
        <Button
          type="submit"
          disabled={
            !title.trim() ||
            !due ||
            !changed ||
            save.isPending ||
            stale ||
            members.isPending ||
            !!members.error
          }
        >
          {t("Save task")}
        </Button>
      </div>
    </form>
  );
}
