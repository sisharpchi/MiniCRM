import { useText } from "../../lib/i18n";
import { Problem } from "../../lib/api";
import { Button } from "./button";
import { LoaderCircle } from "lucide-react";

export function Failure({
  error,
  retry,
}: {
  error: unknown;
  retry?: () => void;
}) {
  const t = useText();
  if (!error) return null;
  const message =
    error instanceof Problem
      ? ({
          400: t("Please check your entries."),
          401: t("Check your email and password."),
          403: t("You do not have access."),
          404: t("This record is unavailable."),
          409: t(
            "This changed. Review the latest version before trying again.",
          ),
          429: t("Too many requests. Please try again later."),
        }[error.status] ?? t("Service unavailable. Please try again later."))
      : t("Check your connection and try again.");
  return (
    <div role="alert" className="rounded-lg bg-red-50 p-3 text-danger">
      {message}
      {retry && (
        <Button className="ml-2" variant="outline" onClick={retry}>
          {t("Try again")}
        </Button>
      )}
    </div>
  );
}

export function Loading() {
  const t = useText();
  return (
    <span role="status" className="flex items-center gap-2 py-4 text-secondary">
      <LoaderCircle className="size-4 motion-safe:animate-spin" />
      {t("Loading…")}
    </span>
  );
}

export function More({
  query,
}: {
  query: {
    hasNextPage: boolean;
    isFetching: boolean;
    fetchNextPage: () => unknown;
  };
}) {
  const t = useText();
  return (
    query.hasNextPage && (
      <Button
        variant="outline"
        disabled={query.isFetching}
        onClick={() => query.fetchNextPage()}
      >
        {t("Load more")}
      </Button>
    )
  );
}
