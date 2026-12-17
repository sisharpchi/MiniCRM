import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Sparkles } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Failure, Loading } from "../../components/ui/status";
import { request, useScope, write } from "../../lib/api";
import { useAssistanceText } from "./text";

type Settings = { aiEnabled: boolean; version: number };

export function useAssistanceSettings() {
  const { path } = useScope();
  return useQuery({
    queryKey: [path, "settings"],
    queryFn: ({ signal }) => request<Settings>(path + "/settings", { signal }),
    refetchInterval: 60000,
  });
}

export function AssistanceSettings() {
  const { path, workspace } = useScope();
  const t = useAssistanceText();
  const query = useAssistanceSettings();
  const client = useQueryClient();
  const state = query.data;
  const update = useMutation({
    mutationFn: (saved: Settings) => write<Settings>(path + "/settings", "PATCH", {
      aiEnabled: !saved.aiEnabled, version: saved.version,
    }),
    onSuccess: (saved) => client.setQueryData([path, "settings"], saved),
    onError: () => query.refetch(),
  });
  return (
    <section className="panel">
      <h2><Sparkles aria-hidden />{t("AI assistance")}</h2>
      {query.isPending ? <Loading /> : <Failure error={query.error} retry={query.refetch} />}
      {state && <p role="status">{t(state.aiEnabled ? "Enabled" : "Disabled")}</p>}
      {workspace.role === "owner" && (
        <>
          <p className="text-secondary">
            {t("OpenAI receives selected text only when someone requests assistance. Enable this after the workspace data review.")}
          </p>
          {state && <Button variant="outline" disabled={update.isPending} onClick={() => update.mutate(state)}>
            {t(state.aiEnabled ? "Disable AI assistance" : "Enable AI assistance")}
          </Button>}
          <Failure error={update.error} />
        </>
      )}
    </section>
  );
}
