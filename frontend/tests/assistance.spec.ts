import { expect, test } from "@playwright/test";

test("AI opt-in and explicit use preserve a manual reply when the provider fails", async ({ page }) => {
  const identity = { userId: "agent", email: "agent@example.test", displayName: "Operator" };
  const workspace = { id: "atlas", name: "Atlas", role: "owner", zone: "Asia/Tashkent", currency: "UZS" };
  const deal = {
    id: "lead", title: "Synthetic inquiry", contact: { id: "person", name: "Synthetic contact" },
    stageId: "new", source: "telegram", replyEligible: true, closedAt: null, version: 1,
    value: null, nextTask: null, pendingTaskCount: 0,
  };
  let consent = false;
  let unavailable = true;
  let generation = 0;
  let sendCount = 0;
  const list = (items: unknown[]) => ({ items, nextCursor: null });
  await page.route("**/api/**", (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const json = (value: unknown, status = 200) => route.fulfill({ json: value, status });
    if (path === "/api/auth/me") return json(identity);
    if (path === "/api/auth/csrf") return json({ token: "test-only" });
    if (path === "/api/workspaces") return json(list([workspace]));
    const resource = path.replace("/api/workspaces/atlas/", "");
    if (resource === "settings") {
      if (request.method() === "PATCH") {
        expect(request.postDataJSON()).toEqual({ aiEnabled: true, version: 1 });
        consent = true;
      }
      return json({ ...workspace, aiEnabled: consent, version: consent ? 2 : 1 });
    }
    if (resource === "members" || resource === "invites" || resource === "tasks" || resource === "deals/lead/messages")
      return json(list([]));
    if (resource === "telegram") return json({ state: "active", version: 1, botUsername: "synthetic_bot" });
    if (resource === "stages") return json([{ id: "new", key: "new", sortOrder: 0, outcome: "open" }]);
    if (resource === "deals/lead") return json(deal);
    if (resource === "ai/draft") {
      generation += 1;
      expect(consent).toBe(true);
      expect(request.postDataJSON()).toEqual({ dealId: "lead", language: "uz" });
      return unavailable ? json({ code: "ai_timeout" }, 503) :
        json({ text: "Ertaga gaplashamiz.", sourceIds: ["synthetic-note"] });
    }
    if (resource === "deals/lead/replies") sendCount += 1;
    return json({ code: "unknown_fixture" }, 404);
  });

  await page.goto("/w/atlas/settings");
  await expect(page.getByRole("button", { name: "Enable AI assistance" })).toBeVisible();
  await page.getByRole("button", { name: "Enable AI assistance" }).click();
  await expect(page.getByRole("button", { name: "Disable AI assistance" })).toBeVisible();
  expect(generation).toBe(0);
  await page.goto("/w/atlas/deals/lead");
  const manual = page.getByLabel("Reply text");
  await manual.fill("My original reply");
  await page.getByRole("button", { name: "Suggest reply" }).click();
  const modal = page.getByRole("dialog", { name: "Suggest reply" });
  await expect(modal).toContainText("sent to OpenAI");
  await modal.getByLabel("Output language").selectOption("uz");
  await modal.getByRole("button", { name: "Generate" }).click();
  await expect(modal.getByRole("alert")).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(manual).toHaveValue("My original reply");
  unavailable = false;
  await page.getByRole("button", { name: "Suggest reply" }).click();
  await modal.getByRole("button", { name: "Generate" }).click();
  await expect(modal.getByLabel("Suggested reply")).toHaveValue("Ertaga gaplashamiz.");
  await modal.getByLabel("Suggested reply").fill("Ertaga soat 10 da gaplashamiz.");
  await modal.getByRole("button", { name: "Replace the current reply" }).click();
  await expect(manual).toHaveValue("Ertaga soat 10 da gaplashamiz.");
  expect(generation).toBe(2);
  expect(sendCount).toBe(0);
  await expect(page.getByRole("button", { name: "Review reply" })).toBeVisible();
});
