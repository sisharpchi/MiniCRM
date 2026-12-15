// Run with Node 22+ against an isolated test host. All identities are generated per run.
import test from "node:test";
import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";

const base = new URL("/api/", process.env.MINICRM_TEST_ORIGIN ?? "http://localhost:5081");
if (!["localhost", "127.0.0.1"].includes(base.hostname)) throw Error("Use a local disposable host");

async function session() {
  const jar = new Map();
  async function request(path, method = "GET", body, expected = 200) {
    const csrf = method === "GET" ? {} : { "X-CSRF-TOKEN": (await request("auth/csrf")).token };
    const res = await fetch(new URL(path, base), {
      method, redirect: "error",
      headers: { cookie: [...jar.values()].join("; "), "content-type": "application/json", ...csrf },
      body: JSON.stringify(body)
    });
    for (const raw of res.headers.getSetCookie()) jar.set(raw.split("=")[0], raw.split(";")[0]);
    assert.ok([expected].flat().includes(res.status), `${method} ${path} expected ${expected}, got ${res.status}`);
    return res.status === 204 ? null : res.json();
  }
  const login = { email: randomUUID() + "@example.invalid", password: randomUUID() };
  await request("auth/register", "POST", { ...login, displayName: "Test operator" }, 201);
  const { userId } = await request("auth/login", "POST", login);
  return { userId, request };
}

test("W1–W3 two workspaces, single use invite, revocation and logout", async () => {
  const [alice, bob, carol] = await Promise.all([session(), session(), session()]);
  const atlas = await alice.request("workspaces", "POST", {name:"Atlas"}, 201);
  const bravo = await bob.request("workspaces", "POST", {name:"Bravo"}, 201);
  const w = "workspaces/" + atlas.id;
  assert.notEqual(atlas.id, bravo.id);
  assert.equal(atlas.role, "owner");
  await bob.request(w + "/members", "GET", undefined, 403);
  const {code} = await alice.request(w + "/invites", "POST", undefined, 201);
  assert.equal((await bob.request("invites/preview", "POST", {code})).name, "Atlas");
  await Promise.all([bob,carol].map(user => user.request("invites/accept","POST",{code},[200,400,404,409])));
  const members = (await alice.request(w + "/members")).items;
  assert.equal(members.length, 2);
  const member = [bob,carol].find(u => members.some(m => u.userId === m.userId && m.role === "member"));
  assert.ok(member);
  await member.request(w + "/invites", "POST", undefined, 403);
  await alice.request(w + "/members/" + member.userId, "DELETE", undefined, 204);
  await member.request(w + "/members", "GET", undefined, 403);
  await alice.request("auth/logout", "POST", undefined, 204);
  await alice.request(w + "/members", "GET", undefined, 401);
});
