import { expect, test, type Page } from "@playwright/test";
import { createWorkspace, signUp } from "./helpers";

async function write(page: Page, path: string, method: string, body?: object) {
  return page.evaluate(async ({ path, method, body }) => {
    const tokenResponse = await fetch("/api/auth/csrf");
    const { token } = await tokenResponse.json();
    const response = await fetch(path, {
      method,
      headers: { "X-CSRF-TOKEN": token, "Content-Type": "application/json" },
      body: JSON.stringify(body),
    });
    return { status: response.status, result: await response.json() };
  }, { path, method, body });
}

test("D1–D3 create from a contact, persist both move paths and reject a stale close", async ({ page, browser, baseURL }) => {
  await page.goto("/");
  await signUp(page, "Synthetic owner");
  const workspace = await createWorkspace(page, "Synthetic pipeline");
  const api = "/api/workspaces/" + workspace;
  const base = "/w/" + workspace;
  const invite = await write(page, api + "/invites", "POST");
  expect(invite.status).toBe(201);

  const colleague = await browser.newContext({ baseURL });
  try {
    const other = await colleague.newPage();
    await other.goto("/");
    await signUp(other, "Synthetic colleague");
    expect((await write(other, "/api/invites/accept", "POST", { code: invite.result.code })).status).toBe(200);
    await other.goto(base + "/pipeline");

    await page.getByRole("link", { name: "Contacts", exact: true }).click();
    await page.getByRole("button", { name: "Add contact" }).click();
    await page.getByLabel("Name", { exact: true }).fill("Synthetic prospect");
    await page.getByRole("button", { name: "Save contact" }).click();
    await expect(page.getByRole("heading", { name: "Synthetic prospect" })).toBeVisible();
    const profile = page.url();
    async function add(title: string, price: string) {
      await page.getByRole("button", { name: "Add deal" }).click();
      const form = page.getByRole("dialog", { name: "Add deal" });
      await form.getByLabel("Deal title").fill(title);
      await form.getByLabel("Quote (UZS)").fill(price);
      await form.getByRole("button", { name: "Save deal" }).click();
      await expect(page.getByRole("heading", { name: title })).toBeVisible();
      return page.url().split("/").at(-1)!;
    }
    const oakId = await add("Synthetic oak", "1200000.05");
    await page.goto(profile);
    const zeroId = await add("Synthetic zero", "0");
    await page.getByRole("link", { name: "Pipeline", exact: true }).click();
    const lane = (name: string) => page.getByRole("region", { name, exact: true });
    const oak = page.getByRole("link", { name: "Synthetic oak" });
    await oak.dragTo(lane("Contacted").getByRole("heading"));
    await expect(lane("Contacted").getByRole("link", { name: "Synthetic oak" })).toBeVisible();
    await page.setViewportSize({ width: 360, height: 800 });
    await page.reload();
    const menu = page.getByRole("combobox", { name: "Move Synthetic zero" });
    await menu.focus();
    await menu.press("ArrowDown");
    await menu.press("Enter");
    await expect(lane("Contacted").getByRole("link", { name: "Synthetic zero" })).toBeVisible();
    await page.reload();
    await expect(lane("Contacted").getByRole("link", { name: "Synthetic zero" })).toBeVisible();
    await expect(lane("Contacted").getByRole("link", { name: "Synthetic oak" })).toBeVisible();

    await menu.selectOption({ label: "Won" });
    const confirm = page.getByRole("dialog", { name: "Confirm Won" });
    await expect(confirm).toContainText("0 UZS");
    const zero = await other.evaluate(async (path) => (await fetch(path)).json(), api + "/deals/" + zeroId);
    expect((await write(other, api + "/deals/" + zeroId, "PUT", {
      version: zero.version, title: "Synthetic revised", value: "0", assigneeId: null,
    })).status).toBe(200);
    const stale = page.waitForResponse((response) => response.url().endsWith("/stage") && response.status() === 409);
    await confirm.getByRole("button", { name: "Confirm Won" }).click();
    expect((await (await stale).json()).code).toBe("stale_version");
    await expect(page.getByRole("alert")).toContainText("Review the latest version");
    const revised = lane("Contacted").getByRole("link", { name: "Synthetic revised" });
    await expect(revised).toBeVisible();
    await page.getByRole("combobox", { name: "Move Synthetic revised" }).selectOption({ label: "Won" });
    await confirm.getByRole("button", { name: "Confirm Won" }).click();
    const won = lane("Won").getByRole("link", { name: "Synthetic revised" });
    await won.click();
    await page.reload();
    await expect(page.getByRole("heading", { name: "Synthetic revised" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Edit deal" })).toHaveCount(0);
    await expect(page.getByRole("combobox", { name: "Move Synthetic revised" })).toHaveCount(0);
    const [record, stages] = await other.evaluate(async ({ api, zeroId }) => Promise.all([
      fetch(api + "/deals/" + zeroId).then((response) => response.json()),
      fetch(api + "/stages").then((response) => response.json()),
    ]), { api, zeroId });
    expect((await write(other, api + "/deals/" + zeroId + "/stage", "PATCH", {
      stageId: stages.find((stage: { key: string }) => stage.key === "new").id,
      version: record.version,
    })).status).toBe(409);
    expect(oakId).not.toBe(zeroId);
  } finally {
    await colleague.close();
  }
});
