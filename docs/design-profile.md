# Design profile · a quote desk

**From the brief** — responsive browser, simple pipeline and Telegram handoff. **Confirmed** — human review. **Design proposal** — prioritize the prospect's name and due time on a white work surface. The first sketch put KPI tiles above the board. They pushed unanswered inquiries below the fold. Move aggregates to Today and reserve one line on Pipeline for count and value.

~~~text
MiniCRM    Atlas Studio     Today   Pipeline   Contacts   Tasks       Demo
Pipeline                                              + Add deal
Open count and value
Search deals       Source    Follow-up                 Board  List
New             Contacted       Negotiation       Won        Lost
count + UZS     ...
[initials, customer, channel]                     Deal detail panel
[service and value]                              history / note
[next task or missing action]                    reply / review
~~~

## Visual decisions

- Use a small folded green M as the signature. Keep navigation calm. Reserve the blue paper plane for Telegram sourcing. The person, service and amount read left to right and top to bottom. Stage markers fill as work advances. The outcome uses a check or cross and a word.
- Paper #FFFFFF, canvas #F5F7F8, ink #162E30, supporting type #56686C, active green #086451, late red #AA3835. Favor borders over elevation. Use 8 px spacing increments, 12 px card corners, tabular figures and system Segoe UI with sans-serif fallback. Page heading 30 px, card focus 16 px, body 14 px, supporting text 12–13 px.
- At 1280 px compare all five lanes. At 768 px allow only the board to scroll sideways. At 360 px default to a stacked list, retain stage actions, make the detail view full width. Keep controls comfortably tappable and the composer above the keyboard.
- Preserve keyboard order, visible focus, Escape to close and focus return. Drag always has a named menu alternative. Never rely solely on color, hover or icons. Announce changes. Respect reduced motion and zoom.
- Write “No follow-up” when a deal needs attention. Distinguish an unknown quote from zero. Pair failures with a path back. Keep draft edits intact when provider requests fail. Use fake identities in screenshots.

Review with a salesperson who reads Russian or Uzbek and enters large UZS amounts on a phone. Ask them to find overdue promises without guidance and tell you exactly when a message would leave the system. See [prototype limits](prototype/README.md).
