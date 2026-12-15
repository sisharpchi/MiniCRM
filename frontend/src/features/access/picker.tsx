import { useMutation } from "@tanstack/react-query";
import { useNavigate, Link } from "react-router-dom";
import { useState } from "react";
import { type Workspace, write } from "../../lib/api";
import { useText } from "../../lib/i18n";
import { Button } from "../../components/ui/button";
import { Failure } from "../../components/ui/status";
import { ArrowRight, Building2, KeyRound } from "lucide-react";

export function Picker({
  teams,
  refresh,
  denied,
}: {
  teams: Workspace[];
  refresh: () => Promise<unknown>;
  denied: boolean;
}) {
  const t = useText();
  const navigate = useNavigate();
  const [code, setCode] = useState("");
  const preview = useMutation({
    mutationFn: () =>
      write<{ name: string }>("/api/invites/preview", "POST", { code }),
  });
  const join = useMutation({
    mutationFn: (name?: string) =>
      name !== undefined
        ? write<Workspace>("/api/workspaces", "POST", { name })
        : write<Workspace>("/api/invites/accept", "POST", { code }),
    onSuccess: async (team) => {
      await refresh();
      navigate("/w/" + encodeURIComponent(team.id) + "/settings");
    },
  });
  return (
    <main className="max-w-4xl space-y-6">
      <h1>{t("Choose a workspace")}</h1>
      {denied && (
        <p role="alert" className="text-danger">
          {t("You do not have access.")}
        </p>
      )}
      {teams.length > 0 && (
        <div className="grid gap-2 sm:grid-cols-2">
          {teams.map((team) => (
            <Link
              key={team.id}
              to={"/w/" + encodeURIComponent(team.id) + "/settings"}
              className="flex items-center gap-3 rounded-xl border bg-white p-4 hover:border-primary"
            >
              <Building2 className="shrink-0 text-primary" />
              <span>
                <b>{team.name}</b>
                <small className="block">
                  {t(team.role === "owner" ? "Owner" : "Member")}
                </small>
              </span>
              <ArrowRight className="ml-auto size-4 shrink-0" />
            </Link>
          ))}
        </div>
      )}
      <Failure error={join.error} />
      <div className="grid gap-4 sm:grid-cols-2">
        <section className="panel">
          <h2>
            <Building2 />
            {t("Create workspace")}
          </h2>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              join.mutate(String(new FormData(e.currentTarget).get("name")));
            }}
          >
            <label>
              {t("Workspace name")}
              <input required name="name" maxLength={100} />
            </label>
            <Button disabled={join.isPending}>{t("Create workspace")}</Button>
          </form>
        </section>
        <section className="panel">
          <h2>
            <KeyRound />
            {t("Join workspace")}
          </h2>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              preview.mutate();
            }}
          >
            <label>
              {t("Join code")}
              <input
                required
                disabled={preview.isPending || join.isPending}
                autoComplete="off"
                value={code}
                onChange={(e) => {
                  setCode(e.target.value);
                  preview.reset();
                }}
              />
            </label>
            <Failure error={preview.error} />
            {!preview.data && (
              <Button variant="outline" disabled={preview.isPending}>
                {t("Preview")}
              </Button>
            )}
          </form>
          {preview.data && (
            <>
              <b>{preview.data.name}</b>
              <Button
                onClick={() => join.mutate(undefined)}
                disabled={join.isPending}
              >
                {t("Join as member")}
              </Button>
            </>
          )}
        </section>
      </div>
    </main>
  );
}
