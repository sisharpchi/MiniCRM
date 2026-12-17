import { expect, test } from "@playwright/test";
import { signUp, createWorkspace } from "./helpers";

test("C1–C2 find a renamed contact, preserve notes and delete only unused contacts", async ({
  page,
}) => {
  await page.goto("/");
  await signUp(page, "Synthetic operator");
  const workspace = await createWorkspace(page, "Synthetic office");
  const base = "/w/" + encodeURIComponent(workspace) + "/contacts";
  const nav = page.getByRole("link", { name: "Contacts", exact: true });
  const button = (name: string) =>
    page.getByRole("button", { name, exact: true });
  await expect(nav, "The workspace needs a Contacts link").toBeVisible();
  await nav.click();
  await expect(page).toHaveURL(base);
  await button("Add contact").click();
  const name = page.getByLabel("Name", { exact: true });
  await expect(name).toHaveAttribute("maxlength", "200");
  await name.fill("  Lola  ");
  await page.getByLabel("Phone", { exact: true }).fill("555-01-23");
  await button("Save contact").click();
  await expect(
    page.getByRole("heading", { name: "Lola", exact: true }),
  ).toBeVisible();
  const original = page.url();
  await button("Edit contact").click();
  await name.fill("Lola Ali");
  await button("Save contact").click();
  await expect(
    page.getByRole("heading", { name: "Lola Ali", exact: true }),
  ).toBeVisible();
  await nav.click();
  const search = page.getByRole("searchbox", { name: "Search contacts" });
  const response = page.waitForResponse(
    (r) => new URL(r.url()).searchParams.get("q") === "LOLA",
  );
  await search.fill("LOLA");
  expect((await response).status()).toBe(200);
  await page.getByRole("link", { name: /Lola Ali/ }).click();
  await expect(page).toHaveURL(original);

  const externalActions: string[] = [];
  page.on("request", (r) => {
    if (r.method() === "POST" && r.url().includes("/replies"))
      externalActions.push("reply");
  });
  const note = "Synthetic <b>internal</b> note";
  await page.getByLabel("Internal note").fill(note);
  await button("Add note").click();
  const entry = page.getByRole("article").filter({ hasText: note });
  await expect(entry).toContainText("Synthetic operator");
  await expect(entry.locator("time")).toHaveAttribute("datetime", /.+/);
  await page.reload();
  await expect(entry).toBeVisible();
  expect(externalActions).toEqual([]);
  await button("Delete contact").click();
  const confirm = page
    .getByRole("dialog")
    .getByRole("button", { name: "Delete", exact: true });
  const denied = page.waitForResponse((r) => r.request().method() === "DELETE");
  await confirm.click();
  expect((await denied).status()).toBe(409);
  await expect(page.getByRole("alert")).toContainText("history");
  await page.keyboard.press("Escape");

  await nav.click();
  await button("Add contact").click();
  await name.fill("Second contact");
  await page.getByLabel("Phone", { exact: true }).fill("5550123");
  await button("Save contact").click();
  await expect(
    page.getByRole("heading", { name: "Second contact" }),
  ).toBeVisible();
  await expect(page.getByText(/same phone or email/)).toBeVisible();
  expect(page.url()).not.toBe(original);
  await button("Delete contact").click();
  const deleted = page.waitForResponse(
    (r) => r.request().method() === "DELETE",
  );
  await confirm.click();
  expect((await deleted).status()).toBe(204);
  await expect(page).toHaveURL(base);
  await expect(page.getByRole("link", { name: /Lola Ali/ })).toBeVisible();
  await expect(page.getByRole("link", { name: /Second contact/ })).toHaveCount(
    0,
  );
});
