import * as Dialog from "@radix-ui/react-dialog";
import type { ReactElement, ReactNode } from "react";
import { Button } from "./button";
import { useText } from "../../lib/i18n";
import { X } from "lucide-react";

export function Modal({
  trigger,
  title,
  children,
  open,
  onOpenChange,
}: {
  trigger: ReactElement;
  title: string;
  children: ReactNode;
  open?: boolean;
  onOpenChange?: (open: boolean) => void;
}) {
  const t = useText();
  return (
    <Dialog.Root open={open} onOpenChange={onOpenChange}>
      <Dialog.Trigger asChild>{trigger}</Dialog.Trigger>
      <Dialog.Portal>
        <Dialog.Overlay className="fixed inset-0 z-40 bg-[#102826]/35" />
        <Dialog.Content
          aria-describedby={undefined}
          className="fixed top-1/2 left-1/2 z-50 max-h-[95dvh] w-[min(450px,95%)] -translate-1/2 space-y-4 overflow-y-auto rounded-2xl bg-white p-5 shadow-lg"
        >
          <Dialog.Title className="pr-12 text-xl font-semibold">
            {title}
          </Dialog.Title>
          <Dialog.Close asChild>
            <Button
              variant="ghost"
              className="absolute right-2 top-2 px-3"
              aria-label={t("Cancel")}
            >
              <X />
            </Button>
          </Dialog.Close>
          {children}
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
