import { expect, test, type Page } from "@playwright/test";

const workspace = { id: "atlas", name: "Atlas", zone: "Asia/Tashkent", currency: "UZS", role: "owner" };
const operator = { userId: "user", displayName: "Operator", email: "operator@example.test" };
const contact = { id: "contact", name: "Synthetic customer" };
const deal = {
  id: "inquiry", contact, title: "Synthetic inquiry", value: null, assigneeId: null,
  stageId: "new", source: "telegram", nextTask: null, pendingTaskCount: 0, closedAt: null,
  lossReason: null, version: 1, replyEligible: true,
};
const stages = ["new", "contacted", "negotiation", "won", "lost"].map((key, sortOrder) => ({
  id: key, key, sortOrder, outcome: sortOrder < 3 ? "open" : key,
}));
const shell = (items: unknown[]) => ({ items, nextCursor: null });
const received = {
  id: "origin", text: "Can we talk tomorrow?", state: "received", requestId: null,
  acknowledgedAt: null, createdAt: "2026-12-15T05:00:00Z",
};

async function stub(page: Page) {
  let connection = { state: "disconnected", botUsername: null as string | null, version: 0 };
  let outbound = 0;
  let attempt: { requestId: string; text: string; state: string; acknowledgedAt: string | null } | undefined;
  const review = { text: "", count: 0 };
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const method = request.method();
    const body = request.postDataJSON();
    const json = (value: unknown, status = 200) => route.fulfill({ json: value, status });
    if (path === "/api/auth/me") return json(operator);
    if (path === "/api/auth/csrf") return json({ token: "test-only" });
    if (path === "/api/workspaces") return json(shell([workspace]));
    const resource = path.replace("/api/workspaces/atlas/", "");
    if (resource === "members" || resource === "invites" || resource === "tasks") return json(shell([]));
    if (resource === "stages") return json(stages);
    if (resource === "telegram" && method === "GET") return json(connection);
    if (resource === "telegram/connect") {
      expect(method).toBe("POST");
      expect(request.headers()["x-csrf-token"]).toEqual("test-only");
      connection = { state: "active", botUsername: "test_desk_bot", version: 1 };
      return json(connection);
    }
    if (resource === "telegram" && method === "DELETE") {
      expect(request.headers()["if-match"]).toEqual('"1"');
      connection = { state: "disconnected", botUsername: "test_desk_bot", version: 2 };
      return route.fulfill({ status: 204 });
    }
    if (resource === "deals/inquiry") return json(deal);
    const result = () => ({ ...attempt, messageId: "attempt" });
    if (resource === "deals/inquiry/messages") {
      return json(shell(attempt ? [received, { ...received, ...attempt, id: "attempt" }] : [received]));
    }
    if (resource === "deals/inquiry/replies/preview") {
      review.text = body.text;
      review.count += 1;
      return json({ text: body.text, recipient: contact.name, botUsername: "test_desk_bot",
        proof: "test-review-" + review.count, expiresAt: new Date(Date.now() + 60000).toISOString() });
    }
    if (resource === "deals/inquiry/replies") {
      expect(body.text).toBe(review.text);
      expect(body.proof).toBe("test-review-" + review.count);
      outbound += 1;
      attempt = { requestId: body.requestId, state: "unknown", text: body.text, acknowledgedAt: null };
      return route.abort();
    }
    if (attempt && resource === "deals/inquiry/replies/" + attempt.requestId) return json(result());
    if (attempt && resource === "deals/inquiry/replies/" + attempt.requestId + "/acknowledge") {
      expect(body.understood).toBe(true);
      attempt.acknowledgedAt = new Date().toISOString();
      return json(result());
    }
    return json({ code: "missing_test_route" }, 404);
  });
  return { sends: () => outbound };
}

test("owner connects and disconnects a dedicated bot with separate confirmation", async ({ page }) => {
  await stub(page);
  await page.goto("/w/atlas/settings");
  await page.getByLabel("Bot token").fill("test-bot-token");
  await page.getByRole("button", { name: "Connect bot", exact: true }).click();
  await expect(page.getByRole("status")).toContainText("@test_desk_bot");
  await page.getByRole("button", { name: "Disconnect bot", exact: true }).click();
  const dialog = page.getByRole("dialog", { name: "Disconnect this bot?" });
  await expect(dialog).toContainText("Conversation history will be kept.");
  await dialog.getByRole("button", { name: "Disconnect bot", exact: true }).click();
  await expect(page.getByRole("status")).toContainText("disconnected");
});

test("a mobile operator reviews edited text and resolves an interrupted send by lookup", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 800 });
  const { sends } = await stub(page);
  await page.goto("/w/atlas/deals/inquiry");
  await expect(page.getByText(received.text)).toBeVisible();
  const editor = page.getByLabel("Reply text");
  const review = page.getByRole("button", { name: "Review reply" });
  await editor.fill("Tomorrow");
  await review.click();
  const dialog = page.getByRole("dialog", { name: "Review reply" });
  await expect(dialog).toContainText("Tomorrow");
  await expect(dialog).toContainText(contact.name);
  await expect(dialog).toContainText("@test_desk_bot");
  await page.keyboard.press("Escape");
  await editor.fill("Today");
  expect(sends()).toBe(0);
  await review.click();
  await expect(dialog).toContainText("Today");
  await dialog.getByRole("button", { name: "Confirm and send" }).click();
  const lookup = page.getByRole("button", { name: "Check delivery status" });
  await expect(lookup).toBeVisible();
  await lookup.click();
  await expect(lookup).toHaveCount(0);
  await expect(review).toBeDisabled();
  await page.getByRole("button", { name: "Acknowledge unknown delivery" }).click();
  await page.getByRole("button", { name: "I understand" }).click();
  await expect(page.getByText("Unknown delivery acknowledged", { exact: true })).toBeVisible();
  await expect(review).toBeEnabled();
  expect(sends()).toBe(1);
});
