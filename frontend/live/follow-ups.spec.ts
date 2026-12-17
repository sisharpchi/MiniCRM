import { expect, test } from "@playwright/test";
import { createWorkspace, signUp } from "./helpers";

test("T1–M1 reconcile linked and standalone tasks with the Today totals", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 800 });
  await page.goto("/");
  await signUp(page, "Synthetic operator");
  const workspace = await createWorkspace(page, "Synthetic follow-ups");
  const api = "/api/workspaces/" + workspace;
  await page.getByRole("link", { name: "Contacts", exact: true }).click();
  await page.getByRole("button", { name: "Add contact" }).click();
  await page.getByLabel("Name", { exact: true }).fill("Synthetic buyer");
  await page.getByRole("button", { name: "Save contact" }).click();
  await page.getByRole("button", { name: "Add deal" }).click();
  await page.getByLabel("Deal title").fill("Synthetic shelving");
  await page.getByLabel("Quote (UZS)").fill("1200000.05");
  await page.getByRole("button", { name: "Save deal" }).click();
  await expect(page.getByRole("heading", { name: "Synthetic shelving" })).toBeVisible();
  const dealId = page.url().split("/").at(-1)!;

  async function addTask(title: string, date: string, assigned = true) {
    await page.getByRole("button", { name: "Add task" }).click();
    const editor = page.getByRole("dialog", { name: "Add task" });
    await editor.getByLabel("Task title").fill(title);
    await editor.getByLabel("Due date and time").fill(date);
    if (!assigned) await editor.getByLabel("Assignee").selectOption("");
    await editor.getByRole("button", { name: "Save task" }).click();
    await expect(page.getByText(title, { exact: true })).toBeVisible();
  }

  await addTask("Measure wall", "2000-11-20T09:59");
  await addTask("Prepare options", "2099-12-15T15:00");
  await page.getByRole("link", { name: "Today", exact: true }).click();
  await expect(page.getByRole("region", { name: "Open deals", exact: true })).toContainText("1,200,000.05 UZS");
  await expect(page.getByRole("region", { name: "Overdue", exact: true })).toContainText("Measure wall");
  await expect(page.getByRole("region", { name: "Missing follow-up", exact: true })).toContainText("No deals");
  await page.getByRole("link", { name: "Tasks", exact: true }).click();
  await addTask("Standalone stock check", "2001-12-15T11:30", false);
  await page.getByRole("combobox", { name: "Assignee", exact: true }).selectOption("unassigned");
  const standalone = page.getByRole("article").filter({ hasText: "Standalone stock check" });
  await expect(standalone.locator("time")).toHaveAttribute("datetime", /^2001-12-15T06:30:00/);
  await expect(page.getByText("Measure wall", { exact: true })).toHaveCount(0);
  await standalone.getByRole("button", { name: "Complete", exact: true }).click();
  await page.getByRole("combobox", { name: "Task status" }).selectOption("completed");
  await expect(standalone.getByText("Completed", { exact: true })).toBeVisible();

  await page.goto("/w/" + workspace + "/deals/" + dealId);
  await page.getByRole("combobox", { name: "Move Synthetic shelving" }).selectOption({ label: "Won" });
  const close = page.getByRole("dialog", { name: "Confirm Won" });
  await expect(close).toContainText("Pending tasks: 2");
  await close.getByRole("button", { name: "Confirm Won" }).click();
  await expect(page.getByRole("status").filter({ hasText: "Tasks cancelled: 2" })).toBeVisible();
  const history = page.getByRole("region", { name: "Tasks", exact: true });
  await expect(history.getByText("Cancelled", { exact: true })).toHaveCount(2);
  await expect(history.getByRole("button", { name: "Add task" })).toHaveCount(0);
  const linked = await page.evaluate(async (path) => (await fetch(path)).json(), api + "/tasks?dealId=" + dealId);
  expect(linked.items.map(({ state }: { state: string }) => state)).toEqual(["cancelled", "cancelled"]);
  await page.getByRole("link", { name: "Today", exact: true }).click();
  await expect(page.getByRole("region", { name: "Won deals", exact: true })).toContainText("1,200,000.05 UZS");
  await expect(page.getByRole("region", { name: "Open deals", exact: true })).toContainText("0 UZS");
});
