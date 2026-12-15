"use strict";
const $ = (selector) => document.querySelector(selector);
const esc = (value) =>
  String(value)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
const icons = {
  Today: "M3 5h18v16H3zM7 3v4M17 3v4M3 10h18M7 14h3M14 14h3M7 17h3",
  Pipeline: "M3 4h4v16H3zM10 4h4v10h-4zM17 4h4v13h-4z",
  Contacts: "M15 21v-2a6 6 0 0 0-12 0v2M9 4a4 4 0 1 0 .01 0M16 5a4 4 0 0 1 0 7M17 14q5 1 5 7",
  Tasks: "M20 12v8H4V4h11M8 11l4 4 9-10",
  List: "M4 6h1m4 0h11M4 12h1m4 0h11M4 18h1m4 0h11",
  Search: "M10 3a7 7 0 1 0 .01 0M15 15l6 6",
  Clock: "M12 3a9 9 0 1 0 .01 0M12 7v5l3 2",
  Close: "M6 6l12 12M18 6 6 18",
  Done: "M5 12l5 5L20 7",
  Plus: "M5 12h14M12 5v14",
  Missing: "M4 12h16",
  Star: "M11 3Q11 12 3 12Q11 12 11 21Q11 12 19 12Q11 12 11 3M19 2v6M16 5h6",
};
const icon = (name, size = 17) =>
  `<svg aria-hidden="true" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="${icons[name]}"/></svg>`;
const telegram =
  '<svg role="img" aria-label="Telegram" viewBox="0 0 24 24" width="18" height="18"><circle cx="12" cy="12" r="12" fill="#218cca"/><path d="M4 11.5 19 5.8l-2.7 13-6-4.5 5.4-5.4-7.3 4.5z" fill="white"/></svg>';
const stages = ["New", "Contacted", "Negotiation", "Won", "Lost"];
const markers = ["#327cc0", "#8062bf", "#c48722", "#0b8460", "#a65858"];
const stageIcon = (i) =>
  `<svg width="18" height="18" viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="${markers[i]}" stroke-width="2"><circle cx="12" cy="12" r="9"/><path d="${["", "M12 12V3a9 9 0 0 1 9 9Z", "M12 12V3a9 9 0 1 1-9 9Z", "M7 12l4 4 6-8", "M8 8l8 8m0-8-8 8"][i]}" fill="${i < 3 ? markers[i] : "none"}"/></svg>`;
const day = "2026-12-15";
const deals = [];
function create(name, title, value, stage = 0, message = "", due = "", task = "Call back") {
  const deal = {
    id: deals.length,
    name,
    title,
    value,
    stage,
    bot: !!message,
    notes: [],
    thread: message ? [{ text: message }] : [],
    draft: "",
    tasks: due ? [{ due: due.includes("T") ? due : day + "T" + due, task }] : [],
  };
  deals.push(deal);
  return deal;
}
create(
  "Malika Karimova",
  "Walnut kitchen",
  12000000,
  0,
  "Hi! Can you come by tomorrow to measure our kitchen? We like the walnut finish.",
  "09:30",
  "Confirm a visit",
);
create("Aziz Bekov", "Oak dining table", 4200000, 0, "Do you have a table that seats six?");
create("Nilufar Saidova", "Reading nook", null, 0, "", "14:00", "Discuss dimensions");
create(
  "Timur Aliyev",
  "Office shelving",
  7800000,
  1,
  "Can you send an estimate for the shelves?",
  "11:00",
  "Share estimate",
);
create("Sabina Norova", "Entryway bench", 2500000, 1, "", "2026-12-16T10:30");
create("Olim Hakimov", "Café counters", 9300000, 1, "We need two counters.", "16:30", "Review sketches");
create("Diyor Usmonov", "Walk-in wardrobe", 16500000, 2, "", "09:00", "Discuss final quote");
create("Kamola Ergasheva", "Home library", 8800000, 2, "Can we use a lighter wood?", "2026-12-17T13:00");
create("Anvar Mirzaev", "Studio fit-out", 22000000, 3, "Thanks for the plans!");
create("Zarina Qodirova", "Children’s desk", 1800000, 3);
create("Jasur Oripov", "Retail display", 6800000, 4);
const dialog = $("dialog");
let returnId = null;
let page = "Pipeline",
  mode = matchMedia("(max-width:760px)").matches ? "List" : "Board",
  dragged,
  timer;
const money = (value) =>
  value === null ? "Unquoted" : value.toLocaleString("en-US").replaceAll(",", " ") + " UZS";
const sum = (rows) => money(rows.reduce((total, d) => total + (d.value || 0), 0));
const pending = (d) => d.tasks.filter((t) => !t.done).sort((a, b) => a.due.localeCompare(b.due));
function when(t) {
  if (!t) return "No follow-up";
  const time = t.due.slice(11);
  if (t.due < day + "T10:00")
    return "Overdue · " + (t.due.startsWith(day) ? time : t.due.replace("T", " "));
  if (t.due.startsWith(day)) return "Today · " + time;
  if (t.due.startsWith("2026-12-16")) return "Tomorrow · " + time;
  return t.due.replace("T", " ");
}
function status(d) {
  if (d.stage > 2) return stages[d.stage];
  return when(pending(d)[0]);
}
function person(d) {
  const initials = d.name
    .split(/\s+/)
    .slice(0, 2)
    .map((s) => s[0])
    .join("")
    .toUpperCase();
  return `<span class="person"><span class="avatar a${d.id % 5}">${esc(initials)}</span>${esc(d.name)}${d.bot ? telegram : ""}</span>`;
}
function card(d) {
  const label = status(d);
  const symbol =
    d.stage === 3 ? "Done" : d.stage === 4 ? "Close" : pending(d).length ? "Clock" : "Missing";
  return `<button class="card" data-id="${d.id}" draggable="${d.stage < 3}">${person(d)}<span class="title">${esc(d.title)}</span><span class="money">${money(d.value)}</span><span class="foot ${label.startsWith("Overdue") ? "late" : d.stage === 3 ? "good" : ""}">${icon(symbol, 15)}${label}</span></button>`;
}
function row(d, task) {
  return `<button class="line" data-id="${d.id}"><span>${person(d)}<small>${esc(task ? task.task : d.title)}</small></span><span>${task ? when(task) : money(d.value)}<small>${stages[d.stage]}${d.stage < 3 && !task ? " · " + status(d) : ""}</small></span></button>`;
}
function render() {
  $("h1").textContent = page;
  $("nav").innerHTML = ["Today", "Pipeline", "Contacts", "Tasks"]
    .map(
      (p) =>
        `<button data-page="${p}" ${page === p ? 'aria-current="page"' : ""}>${icon(p)}${p}</button>`,
    )
    .join("");
  $("#tools").hidden = page !== "Pipeline";
  $(".switch").innerHTML = ["Board", "List"]
    .map(
      (m) =>
        `<button data-mode="${m}" aria-pressed="${m === mode}">${icon(m === "Board" ? "Pipeline" : "List", 15)}${m}</button>`,
    )
    .join("");
  const open = deals.filter((d) => d.stage < 3),
    missing = open.filter((d) => !pending(d).length);
  const tasks = open
    .flatMap((d) => pending(d).map((t) => ({ d, t })))
    .sort((a, b) => a.t.due.localeCompare(b.t.due));
  const none = '<p class="empty">All caught up</p>';
  let html = "",
    subtitle = `${open.length} open deals · ${sum(open)} · ${open.filter((d) => d.value === null).length} unquoted`;
  if (page === "Pipeline") {
    const query = $("#query").value.toLowerCase().trim(),
      due = $("#due").selectedIndex;
    const rows = deals.filter(
      (d) =>
        (d.name + " " + d.title).toLowerCase().includes(query) &&
        (!$("#source").selectedIndex || $("#source").value === (d.bot ? "Telegram" : "Manual")) &&
        (!due || status(d).startsWith(["", "Overdue", "Today", "No follow-up"][due])),
    );
    if (!rows.length) html = '<p class="empty">No matching deals. Try a different search or filter.</p>';
    else if (mode === "List") html = '<div class="list">' + rows.map((d) => row(d)).join("") + "</div>";
    else
      html =
        '<div class="board">' +
        stages
          .map((stage, i) => {
            const lane = rows.filter((d) => d.stage === i);
            return `<section class="lane s${i}" data-stage="${i}"><h2>${stageIcon(i)}${stage} <span class="count">${lane.length}</span></h2><div class="total">${sum(lane)}</div>${lane.map(card).join("") || '<p class="empty">No deals</p>'}</section>`;
          })
          .join("") +
        "</div>";
  } else if (page === "Contacts") {
    subtitle = "Open a customer to see their deal and notes";
    html =
      '<div class="list">' +
      [...deals]
        .sort((a, b) => a.name.localeCompare(b.name))
        .map((d) => row(d))
        .join("") +
      "</div>";
  } else {
    if (page === "Today")
      html = `<div class="metrics"><div>Open value<b>${sum(open)}</b></div><div>Won value<b>${sum(deals.filter((d) => d.stage === 3))}</b></div><div>Without a next step<b>${missing.length}</b></div></div>`;
    subtitle = `${tasks.length} pending · 15 December 2026 · Tashkent`;
    html +=
      '<div class="list">' +
      ["Overdue", "Due today", "Later"]
        .map((label, i) => {
          const entries = tasks.filter(
            ({ t }) => (t.due < day + "T10:00" ? 0 : t.due.startsWith(day) ? 1 : 2) === i,
          );
          return `<h2>${label} (${entries.length})</h2>${entries.map(({ d, t }) => row(d, t)).join("") || none}`;
        })
        .join("") +
      "<h2>No follow-up</h2>" +
      (missing.map((d) => row(d)).join("") || none) +
      "</div>";
  }
  $("#subtitle").textContent = subtitle;
  $("#content").innerHTML = html;
}
function show(title, html) {
  dialog.innerHTML = `<div class="heading"><h2 id="detailTitle">${esc(title)}</h2><button id="close" aria-label="Close">${icon("Close")}</button></div>${html}`;
  if (!dialog.open) dialog.showModal();
  $("#close").onclick = () => dialog.close();
  $("#close").focus();
  dialog.scrollTop = 0;
}
function inform(text) {
  clearTimeout(timer);
  $("#notice").textContent = text;
  timer = setTimeout(() => ($("#notice").textContent = ""), 3000);
}
function update(d, notice = "") {
  render();
  detail(d, notice);
}
function move(d, i) {
  if (d.stage > 2 || d.stage === i) return;
  if (i < 3) {
    d.stage = i;
    update(d, "Moved to " + stages[i]);
    return;
  }
  show(
    "Close as " + stages[i] + "?",
    `${person(d)}<p>${esc(d.title)} · ${money(d.value)}</p><p>${pending(d).length} pending tasks will be cancelled. This outcome is final.</p>
    ${i === 3 && d.value === null ? '<p class="late">Enter a value before marking this deal won.</p>' : '<button class="primary" id="confirm">Confirm ' + stages[i] + "</button>"}
    <button class="plain" id="back">Back to deal</button>`,
  );
  $("#back").onclick = () => detail(d);
  if ($("#confirm"))
    $("#confirm").onclick = () => {
      d.stage = i;
      pending(d).forEach((t) => (t.done = "Cancelled"));
      dialog.close();
      render();
      inform("Deal closed as " + stages[i]);
    };
}
function review(d) {
  show(
    "Review reply",
    `${person(d)}<p class="muted">From @atlas_demo_bot · Telegram</p><p class="preview">${esc(d.draft)}</p><p>Simulation only. No message will leave this browser.</p><div class="actions"><button id="edit">Edit reply</button><button class="primary" id="send">Simulate send</button></div>`,
  );
  $("#edit").onclick = () => {
    detail(d);
    $("#reply").focus();
  };
  $("#send").onclick = () => {
    d.thread.push({ out: true, text: d.draft });
    d.draft = "";
    detail(d, "Simulated reply added. Nothing was sent.");
  };
}
function detail(d, notice = "") {
  const active = d.stage < 3;
  show(
    d.title,
    `${person(d)}<p>${money(d.value)} · ${stages[d.stage]}</p>
    ${notice ? '<p role="status" class="preview">' + esc(notice) + "</p>" : ""}
    ${active ? `<div class="actions"><select aria-label="Move to stage" id="stage">${stages.map((s, i) => `<option ${i === d.stage ? "selected" : ""}>${s}</option>`).join("")}</select><button id="move">Move deal</button><button id="quote">Edit value</button></div>` : ""}
    ${d.bot ? `<h3>Telegram · @atlas_demo_bot</h3>${d.thread.map((m) => `<p class="bubble ${m.out ? "out" : ""}"><small>${m.out ? "You · Simulated" : esc(d.name)}</small><br>${esc(m.text)}</p>`).join("")}` : ""}
    ${d.bot && active ? `<textarea id="reply" aria-label="Reply" maxlength="4096" placeholder="Write a reply…">${esc(d.draft)}</textarea><div class="actions"><button id="draft">${icon("Star")} Draft reply</button><button id="review" class="primary">Review reply</button></div>` : ""}
    <h3>Follow-ups</h3>
    ${d.tasks.map((t, i) => `<div class="line"><span>${esc(t.task)}<small>${t.done || when(t)}</small></span>${!t.done ? `<button data-complete="${i}">Complete</button>` : ""}</div>`).join("") || '<p class="muted">No tasks yet</p>'}
    ${active ? '<button class="plain" id="schedule" aria-label="Schedule follow-up">＋ Schedule follow-up</button>' : ""}
    <h3>Internal notes</h3>${d.notes.map((t) => `<p class="bubble">${esc(t)}</p>`).join("")}
    <form id="note"><label><input aria-label="Internal note" placeholder="Add a private team note" required maxlength="4000"></label><button>Save note</button></form>`,
  );
  $("#note").onsubmit = (e) => {
    e.preventDefault();
    const value = $("#note input").value.trim();
    if (value) {
      d.notes.push(value);
      detail(d, "Note saved");
    }
  };
  if (!active) return;
  $("#move").onclick = () => move(d, $("#stage").selectedIndex);
  $("#quote").onclick = () => amountForm(d);
  dialog.querySelectorAll("[data-complete]").forEach(
    (b) =>
      (b.onclick = () => {
        d.tasks[b.dataset.complete].done = "Completed";
        update(d, "Task completed");
      }),
  );
  $("#schedule").onclick = () => {
    show(
      "Schedule follow-up",
      `${person(d)}<form id="task"><label>Task<input required maxlength="200" pattern=".*\\S.*" value="Call back"></label><label>Due in Tashkent<input required type="datetime-local" max="2099-12-31T23:59" min="2020-01-01T00:00" value="${day}T15:00"></label><div class="actions"><button class="primary">Save task</button><button type="button" id="back">Cancel</button></div></form>`,
    );
    $("#back").onclick = () => detail(d);
    $("#task").onsubmit = (e) => {
      e.preventDefault();
      const [title, due] = $("#task").elements;
      d.tasks.push({ task: title.value.trim(), due: due.value });
      update(d, "Follow-up scheduled");
    };
  };
  if (!d.bot) return;
  const reply = $("#reply");
  function sync() {
    d.draft = reply.value;
    $("#review").disabled = !d.draft.trim();
    $("#draft").disabled = !!d.draft;
  }
  reply.oninput = sync;
  sync();
  $("#draft").onclick = () => {
    reply.value =
      d.id === 0
        ? "Hi Malika, we can arrange a measurement visit. What time tomorrow would work for you?"
        : "Thank you for getting in touch! When would be a good time to discuss the details?";
    sync();
    reply.focus();
  };
  $("#review").onclick = () => review(d);
}
function amountForm(d) {
  show(
    d ? "Edit value" : "Add deal",
    `<form id="entry">${d ? person(d) : '<label>Contact name<input id="name" required pattern=".*\\S.*" maxlength="200"></label><label>Deal title<input id="title" required pattern=".*\\S.*" maxlength="200"></label>'}
    <label>Value in UZS<input id="amount" type="number" min="0" max="999999999999" step="1" placeholder="Unquoted" value="${d?.value ?? ""}"></label>
    <p class="muted">Demo only. Use fictional details and whole UZS.</p><button class="primary">${d ? "Save value" : "Create deal"}</button></form>`,
  );
  $("#entry").onsubmit = (e) => {
    e.preventDefault();
    const value = $("#amount").value === "" ? null : $("#amount").valueAsNumber;
    if (d) {
      d.value = value;
      update(d, "Value saved");
    } else {
      create($("#name").value.trim(), $("#title").value.trim(), value);
      page = "Pipeline";
      $("#query").value = "";
      $("#source").selectedIndex = $("#due").selectedIndex = 0;
      dialog.close();
      render();
      inform("Deal added to New");
    }
  };
}
$("#search").insertAdjacentHTML("afterbegin", icon("Search"));
$("#reset").onclick = () => location.reload();
dialog.onclose = () => {
  if (document.activeElement === document.body) {
    const target = content.querySelector('[data-id="' + returnId + '"]');
    (target || $("#add")).focus();
  }
};
$("#add").onclick = () => {
  returnId = null;
  amountForm();
};
$("#query").oninput = render;
$("#source").onchange = $("#due").onchange = render;
$("nav").onclick = (e) => {
  const b = e.target.closest("button");
  if (b) {
    page = b.dataset.page;
    render();
    $("nav [aria-current]").focus();
  }
};
$(".switch").onclick = (e) => {
  const b = e.target.closest("button");
  if (b) {
    mode = b.dataset.mode;
    render();
    $(".switch [aria-pressed=true]").focus();
  }
};
const content = $("#content");
content.onclick = (e) => {
  const card = e.target.closest("[data-id]");
  if (card) {
    returnId = card.dataset.id;
    detail(deals[returnId]);
  }
};
content.ondragstart = (e) => {
  dragged = deals[e.target.dataset.id];
  e.dataTransfer.setData("text/plain", String(dragged.id));
};
content.ondragover = (e) => {
  const lane = e.target.closest(".lane");
  if (lane && dragged) {
    e.preventDefault();
    lane.classList.add("over");
  }
};
content.ondragleave = (e) => e.target.closest(".lane")?.classList.remove("over");
content.ondrop = (e) => {
  e.preventDefault();
  const lane = e.target.closest(".lane");
  if (lane && dragged) {
    lane.classList.remove("over");
    returnId = dragged.id;
    move(dragged, Number(lane.dataset.stage));
    dragged = null;
  }
};
content.ondragend = () => {
  dragged = null;
};
render();
