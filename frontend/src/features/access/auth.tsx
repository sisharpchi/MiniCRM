import { useMutation } from "@tanstack/react-query";
import { useState } from "react";
import { write } from "../../lib/api";
import { useText } from "../../lib/i18n";
import { Button } from "../../components/ui/button";
import { Failure } from "../../components/ui/status";
import { ArrowRight, KeyRound, UserRoundPlus } from "lucide-react";

export function Auth({
  expired,
  refresh,
}: {
  expired: boolean;
  refresh: () => void;
}) {
  const t = useText();
  const [register, setRegister] = useState(false);
  const [created, setCreated] = useState(false);
  const [email, setEmail] = useState("");
  const action = useMutation({
    mutationFn: (form: FormData) =>
      write(
        "/api/auth/" + (register ? "register" : "login"),
        "POST",
        Object.fromEntries(form),
      ),
    onSuccess: () => {
      if (register) {
        setCreated(true);
        setRegister(false);
      } else refresh();
    },
  });
  const heading = register ? t("Create account") : t("Sign in");
  const Icon = register ? UserRoundPlus : KeyRound;
  return (
    <main className="grid min-h-[75dvh] place-items-center">
      <section className="panel w-full max-w-md sm:p-8">
        <Icon className="size-12 rounded-xl bg-emerald-50 p-3 text-primary" />
        <h1>{heading}</h1>
        {created ? (
          <p role="status">{t("Account created. Sign in to continue.")}</p>
        ) : (
          expired && <p role="alert">{t("Please sign in again.")}</p>
        )}
        <form
          key={String(register)}
          onSubmit={(e) => {
            e.preventDefault();
            action.mutate(new FormData(e.currentTarget));
          }}
        >
          {register && (
            <label>
              {t("Your name")}
              <input
                autoComplete="name"
                maxLength={100}
                required
                name="displayName"
              />
            </label>
          )}
          <label>
            {t("Email")}
            <input
              type="email"
              required
              autoComplete="username"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              name="email"
            />
          </label>
          <label>
            {t("Password")}
            <input
              type="password"
              name="password"
              minLength={register ? 12 : undefined}
              autoComplete={register ? "new-password" : "current-password"}
              required
            />
            {register && <small>{t("At least 12 characters")}</small>}
          </label>
          <Failure error={action.error} />
          <Button disabled={action.isPending}>
            {heading}
            <ArrowRight />
          </Button>
        </form>
        <div className="border-t pt-3 text-center text-secondary">
          {register ? t("Already registered?") : t("New here?")}
          <Button
            variant="ghost"
            disabled={action.isPending}
            onClick={() => {
              setRegister(!register);
              setCreated(false);
              action.reset();
            }}
          >
            {register ? t("Sign in") : t("Create account")}
          </Button>
        </div>
      </section>
    </main>
  );
}
