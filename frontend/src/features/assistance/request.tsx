import { useContext, useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { Sparkles } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Modal } from "../../components/ui/dialog";
import { Failure } from "../../components/ui/status";
import { Problem, useScope, write } from "../../lib/api";
import { Locale, languages, type Language, useText } from "../../lib/i18n";
import { useAssistanceSettings } from "./settings";
import { useAssistanceText } from "./text";

type Source =
  | { kind: "summary"; contactId: string }
  | { kind: "draft"; dealId: string; current: string; apply: (text: string) => void };

export function AssistanceRequest(props: Source) {
  const { path } = useScope();
  const { lang } = useContext(Locale);
  const t = useAssistanceText();
  const common = useText();
  const [open, setOpen] = useState(false);
  const [language, selectLanguage] = useState(lang);
  const [answer, setAnswer] = useState("");
  const settings = useAssistanceSettings();
  const draft = props.kind === "draft";
  const id = draft ? props.dealId : props.contactId;
  const ai = useMutation({
    mutationFn: (output: Language) => write<{ text: string; sourceIds: string[] }>(
      path + (draft ? "/ai/draft" : "/ai/summary"),
      "POST",
      draft ? { dealId: id, language: output } : { contactId: id, language: output },
    ),
    onSuccess: (result) => setAnswer(result.text),
  });
  const action = t(draft ? "Suggest reply" : "Summarize contact");
  if (settings.data?.aiEnabled !== true) return null;

  function changeOpen(next: boolean) {
    if (ai.isPending) return;
    setOpen(next);
    if (!next) {
      ai.reset();
      setAnswer("");
    }
  }
  const empty = ai.error instanceof Problem && ai.error.code === "ai_no_context";
  return (
    <Modal title={action} open={open} onOpenChange={changeOpen}
      trigger={<Button variant="outline" type="button"><Sparkles aria-hidden />{action}</Button>}>
      <p>{t(draft ? "Selected recent messages for this deal are sent to OpenAI." :
        "Selected recent notes and messages are sent to OpenAI.")}</p>
      <label className="block">
        {t("Output language")}
        <select value={language} disabled={ai.isPending} onChange={(e) => selectLanguage(e.target.value as Language)}>
          {Object.entries(languages).map(([value, label]) => <option value={value} key={value}>{label}</option>)}
        </select>
      </label>
      <Button type="button" disabled={ai.isPending} onClick={() => ai.mutate(language)}>
        {ai.isPending ? common("Loading…") : t("Generate")}
      </Button>
      {empty ? <p role="status">{t(draft ? "There are no suitable messages for a suggestion. You can type your reply." :
        "There is no suitable activity to summarize yet.")}</p> : <Failure error={ai.error} />}
      {!!ai.data && (
        <>
          <label className="block">
            {t(draft ? "Suggested reply" : "Summary")}
            <textarea rows={6} maxLength={4096} value={answer} onChange={(e) => setAnswer(e.target.value)} />
          </label>
          <p className="text-secondary">{t("Review the result and verify facts before use.")}</p>
          {draft && props.current.trim() && <p>{t("Keep your current reply by closing this window.")}</p>}
          {draft && <Button type="button" disabled={ai.isPending || !answer.trim()} onClick={() => {
            props.apply(answer);
            changeOpen(false);
          }}>{t(props.current.trim() ? "Replace the current reply" : "Use suggested reply")}</Button>}
        </>
      )}
    </Modal>
  );
}
